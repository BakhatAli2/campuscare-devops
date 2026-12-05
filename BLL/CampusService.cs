using CampusCare;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using System.Threading.Channels;

public sealed class CampusService(ICampusRepository repository, IPasswordHasher<User> hasher,
    ITokenIssuer tokens, IMemoryCache cache, Channel<Guid> queue, ICampusEvents events, HostelAssistant assistant)
{
    public async Task<ServiceResult> Register(Credentials input)
    {
        if (!ValidAccount(input)) return ServiceResult.Invalid("Enter a valid email, name and password of at least 10 characters.");
        var user = new User { Email = input.Email.Trim().ToLowerInvariant(), Name = input.Name!.Trim() };
        if (await repository.EmailExists(user.Email)) return ServiceResult.Conflict("Email is already registered.");
        user.Hash = hasher.HashPassword(user, input.Password);
        repository.AddUser(user);
        if (await repository.Save() != SaveOutcome.Saved) return ServiceResult.Conflict("Account could not be created.");
        return ServiceResult.Success(tokens.Issue(user));
    }

    public async Task<ServiceResult> Login(Credentials input)
    {
        if (string.IsNullOrWhiteSpace(input.Email) || string.IsNullOrEmpty(input.Password)) return ServiceResult.Unauthorized();
        var email = input.Email.Trim().ToLowerInvariant();
        var user = await repository.UserByEmail(email);
        if (user is null || hasher.VerifyHashedPassword(user, user.Hash, input.Password) == PasswordVerificationResult.Failed)
            return ServiceResult.Unauthorized();
        return ServiceResult.Success(tokens.Issue(user));
    }

    public async Task<ServiceResult> AddCategory(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 60) return ServiceResult.Invalid();
        var name = input.Text.Trim();
        if (await repository.CategoryExists(name)) return ServiceResult.Conflict();
        repository.AddCategory(name);
        if (await repository.Save() != SaveOutcome.Saved) return ServiceResult.Conflict();
        cache.Remove("categories");
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> AddStaff(Credentials input, string role = "Staff")
    {
        if (!ValidAccount(input)) return ServiceResult.Invalid("Enter a valid name, email and password.");
        var user = new User { Email = input.Email.Trim().ToLowerInvariant(), Name = input.Name!.Trim(), Role = role };
        if (await repository.EmailExists(user.Email)) return ServiceResult.Conflict("Email is already registered.");
        user.Hash = hasher.HashPassword(user, input.Password);
        repository.AddUser(user);
        if (await repository.Save() != SaveOutcome.Saved) return ServiceResult.Conflict();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> Detail(Guid id, CampusActor actor)
    {
        var complaint = await repository.VisibleComplaint(id, actor, includeHistory: true);
        return complaint is null ? ServiceResult.Missing() : ServiceResult.Success(complaint.View(await repository.StaffName(complaint.StaffId)));
    }

    public async Task<ServiceResult> Create(NewComplaint input, CampusActor actor)
    {
        if (string.IsNullOrWhiteSpace(input.Room) || input.Room.Length > 40 ||
            string.IsNullOrWhiteSpace(input.Description) || input.Description.Length > 1200 ||
            !await repository.CategoryExists(input.Category)) return ServiceResult.Invalid("Enter a room, category and description.");
        var ticket = new Complaint { StudentId = actor.Id, Room = input.Room.Trim(), Category = input.Category, Description = input.Description.Trim() };
        ticket.Record("Request submitted");
        repository.AddComplaint(ticket);
        if (await repository.Save() != SaveOutcome.Saved) return ServiceResult.Conflict();
        queue.Writer.TryWrite(ticket.Id);
        await events.Publish(ticket);
        return ServiceResult.Created($"/api/complaints/{ticket.Id}", ticket.View(null));
    }

    public async Task<ServiceResult> Assign(Guid id, Assignment input)
    {
        var ticket = await repository.FindComplaint(id);
        if (ticket is null) return ServiceResult.Missing();
        if (ticket.Version != input.Version || ticket.Status is not ("Pending" or "Assigned"))
            return ServiceResult.Conflict("Refresh the request before assigning.");
        if (input.Priority is not ("Low" or "Medium" or "High" or "Urgent") ||
            !await repository.IsStaff(input.StaffId)) return ServiceResult.Invalid();
        var previousStaff = ticket.StaffId;
        ticket.StaffId = input.StaffId;
        ticket.Priority = input.Priority;
        ticket.Status = "Assigned";
        repository.AddNotice(new() { UserId = input.StaffId, Text = $"Assigned request: {ticket.Description}" });
        var result = await Update(ticket, "Technician assigned.");
        if (result.Kind == ResultKind.Success && previousStaff is Guid previous && previous != ticket.StaffId)
            await events.UserChanged(previous);
        return result;
    }

    public async Task<ServiceResult> SetStatus(Guid id, Progress input, CampusActor actor)
    {
        var ticket = await repository.VisibleComplaint(id, actor);
        if (ticket is null) return ServiceResult.Missing();
        if (ticket.Version != input.Version || !Workflow.Allows(ticket.Status, input.Status, actor.Role))
            return ServiceResult.Conflict("This request changed or the status transition is invalid.");
        if (input.Notes is null || input.Notes.Length > 1200) return ServiceResult.Invalid();
        if (input.Status == "Awaiting verification" && string.IsNullOrWhiteSpace(input.Notes))
            return ServiceResult.Invalid("Enter a repair note.");
        ticket.Status = input.Status;
        return await Update(ticket, input.Notes.Trim());
    }

    public async Task<ServiceResult> Feedback(Guid id, Review input, CampusActor actor)
    {
        var ticket = await repository.VisibleComplaint(id, actor);
        if (ticket is null) return ServiceResult.Missing();
        if (input.Rating is < 1 or > 5 || input.Comment is null || input.Comment.Length > 1200) return ServiceResult.Invalid();
        if (ticket.Status != "Resolved" || ticket.Rating.HasValue) return ServiceResult.Conflict();
        ticket.Rating = input.Rating;
        ticket.Comment = input.Comment;
        ticket.Version++;
        if (await repository.Save() != SaveOutcome.Saved) return ServiceResult.Conflict();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> ReadNotice(long id, CampusActor actor)
    {
        var userId = actor.Id;
        var notice = await repository.Notice(id, userId);
        if (notice is null) return ServiceResult.Missing();
        notice.Read = true;
        if (await repository.Save() != SaveOutcome.Saved) return ServiceResult.Conflict();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> Ask(TextInput input, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 500) return ServiceResult.Invalid();
        return ServiceResult.Success(await assistant.Ask(input.Text, token));
    }

    public async Task<ServiceResult> AddKnowledge(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > 6000) return ServiceResult.Invalid();
        repository.AddKnowledge(input.Text.Trim());
        if (await repository.Save() != SaveOutcome.Saved) return ServiceResult.Conflict();
        cache.Remove("knowledge");
        return ServiceResult.Success();
    }


    public async Task<IReadOnlyList<string>> Categories() =>
        await cache.GetOrCreateAsync("categories", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return repository.Categories();
        }) ?? [];

    public Task<IReadOnlyList<StaffChoice>> Staff() => repository.Staff();
    public Task<IReadOnlyList<NoticeView>> Notifications(CampusActor actor) => repository.Notifications(actor.Id);
    public Task<IReadOnlyList<StatusCount>> Summary() => repository.Summary();
    public Task<IReadOnlyList<CategoryCount>> ByCategory() => repository.ByCategory();

    public async Task<IReadOnlyList<Ticket>> List(CampusActor actor, string? status, string? category, DateTimeOffset? since)
    {
        var rows = await repository.Complaints(actor, status, category);
        var staff = (await repository.Staff()).ToDictionary(person => person.Id, person => person.Name);
        return rows.Where(row => since is null || row.Created >= since).OrderByDescending(row => row.Created)
            .Select(row => row.View(row.StaffId is Guid id ? staff.GetValueOrDefault(id) : null)).ToArray();
    }

    private async Task<ServiceResult> Update(Complaint ticket, string notes)
    {
        ticket.Version++;
        ticket.Record(notes);
        repository.AddNotice(new() { UserId = ticket.StudentId, Text = $"{ticket.Description}: {ticket.Status}" });
        if (await repository.Save() != SaveOutcome.Saved)
            return ServiceResult.Conflict("The request changed. Refresh and try again.");
        await events.Publish(ticket);
        return ServiceResult.Success();
    }

    private static bool ValidAccount(Credentials credentials) =>
        credentials.Email is { Length: > 3 and <= 254 } && System.Net.Mail.MailAddress.TryCreate(credentials.Email, out _) &&
        credentials.Password is { Length: >= 10 and <= 128 } && credentials.Name?.Trim() is { Length: > 0 and <= 80 };
}
