using CampusCare;

public interface IHostelOperationsRepository
{
    Task<ResidentView[]> Residents(CampusActor actor);
    Task<bool> IsStudent(Guid id);
    Task<ResidentProfile?> Profile(Guid studentId);
    Task<Guid?> ActiveHostel(Guid studentId);
    Task<PassView[]> Passes(CampusActor actor);
    Task<ResidencePass?> Pass(Guid id);
    Task<RoomLogView[]> RoomHistory(Guid roomId);
    Task<bool> HasCheckIn(Guid allocationId);
    void Add(ResidentProfile profile);
    void Add(ResidencePass pass);
    void Add(RoomLog entry);
}

public sealed class HostelOperationsService(IHostelOperationsRepository operations, IResidenceRepository residence,
    ICampusRepository campus, ICampusEvents events)
{
    public Task<ResidentView[]> Residents(CampusActor actor) => operations.Residents(actor);
    public Task<PassView[]> Passes(CampusActor actor) => operations.Passes(actor);

    public async Task<ServiceResult> SaveProfile(Guid studentId, ProfileForm input)
    {
        if (!await operations.IsStudent(studentId)) return ServiceResult.Missing();
        if (!Fits(input.Department, 80) || input.Semester is < 1 or > 16 || !Fits(input.Guardian, 80) ||
            !Phone(input.Phone) || !Phone(input.EmergencyPhone))
            return ServiceResult.Invalid("Enter department, semester (1–16), guardian name and valid contact numbers.");
        var profile = await operations.Profile(studentId);
        if (profile is null)
        {
            profile = new ResidentProfile { StudentId = studentId };
            operations.Add(profile);
        }
        profile.Department = input.Department.Trim();
        profile.Semester = input.Semester;
        profile.Phone = input.Phone.Trim();
        profile.Guardian = input.Guardian.Trim();
        profile.EmergencyPhone = input.EmergencyPhone.Trim();
        return await Save();
    }

    public async Task<ServiceResult> RequestPass(PassForm input, CampusActor actor)
    {
        var today = Today;
        if (input.Kind is not ("Visitor" or "Leave") || !Fits(input.Details, 300) || !Phone(input.Contact) ||
            input.Start < today || input.Start > today.AddYears(1) ||
            input.End < input.Start || input.End > input.Start.AddDays(90) ||
            (input.Kind == "Visitor" && input.Start != input.End))
            return ServiceResult.Invalid("Enter a valid date, contact number, and visitor details or leave reason. A visit is for one day.");
        var hostel = await operations.ActiveHostel(actor.Id);
        if (hostel is not Guid hostelId) return ServiceResult.Conflict("You need an active hostel allocation to submit this request.");
        operations.Add(new ResidencePass
        {
            StudentId = actor.Id, HostelId = hostelId, Kind = input.Kind, Details = input.Details.Trim(),
            Contact = input.Contact.Trim(), Start = input.Start, End = input.End
        });
        return await Save();
    }

    public async Task<ServiceResult> DecidePass(Guid id, PassDecision input, CampusActor actor)
    {
        var pass = await operations.Pass(id);
        if (pass is null || !await Manages(pass.HostelId, actor)) return ServiceResult.Missing();
        var action = input.Action;
        var today = Today;
        var valid = (pass.Status, action) switch
        {
            ("Pending", "Approved") => pass.End >= today,
            ("Pending", "Rejected") => true,
            ("Approved", "Entered") => pass.Kind == "Visitor" && pass.Start == today,
            ("Entered", "Exited") => pass.Kind == "Visitor",
            _ => false
        };
        if (valid && action is ("Approved" or "Entered") && await operations.ActiveHostel(pass.StudentId) != pass.HostelId)
            return ServiceResult.Conflict("The student no longer has an active allocation in this hostel.");
        if (!valid) return ServiceResult.Conflict("This action is unavailable for the current status or visit date.");
        if (action == "Rejected" && !Fits(input.Reason, 300))
            return ServiceResult.Invalid("Enter a rejection reason of up to 300 characters.");
        if (action == "Entered") pass.EntryAt = DateTimeOffset.UtcNow;
        if (action == "Exited") pass.ExitAt = DateTimeOffset.UtcNow;
        if (action == "Rejected") pass.Decision = input.Reason!.Trim();
        pass.Status = action;
        return await Notify(pass.StudentId, $"{pass.Kind} request: {action}.");
    }

    public async Task<ServiceResult> Transfer(Guid id, RoomMovement input, CampusActor actor)
    {
        var allocation = await residence.Allocation(id);
        if (allocation is null || allocation.Status != "Active") return ServiceResult.Missing();
        var source = await residence.Room(allocation.RoomId);
        var target = await residence.Room(input.DestinationId);
        if (source is null || target is null || !await Manages(source.HostelId, actor) ||
            !await Manages(target.HostelId, actor)) return ServiceResult.Missing();
        if (source.Id == target.Id || !Fits(input.Reason, 300))
            return ServiceResult.Invalid("Select a different room and enter a transfer reason.");
        if (await residence.Occupied(target.Id) >= target.Capacity) return ServiceResult.Conflict("The destination room is full.");
        // Both room versions protect against stale releases, transfers, and approvals.
        source.Version++;
        target.Version++;
        allocation.RoomId = target.Id;
        operations.Add(new RoomLog
        {
            RoomId = source.Id, DestinationId = target.Id, AllocationId = allocation.Id,
            Event = "Transfer", Notes = input.Reason.Trim(), ActorId = actor.Id
        });
        return await Notify(allocation.StudentId, $"Room transfer: {source.Number} → {target.Number}.");
    }

    public async Task<ServiceResult> CheckIn(Guid id, CampusActor actor)
    {
        var allocation = await residence.Allocation(id);
        if (allocation is null || allocation.Status != "Active") return ServiceResult.Missing();
        var room = await residence.Room(allocation.RoomId);
        if (room is null || !await Manages(room.HostelId, actor)) return ServiceResult.Missing();
        if (await operations.HasCheckIn(id)) return ServiceResult.Conflict("The student already checked in.");
        room.Version++;
        operations.Add(new RoomLog { RoomId = room.Id, AllocationId = id, Event = "Check-in", ActorId = actor.Id });
        return await Notify(allocation.StudentId, $"Check-in recorded for room {room.Number}.");
    }

    public async Task<ServiceResult> Inspect(Guid id, TextInput input, CampusActor actor)
    {
        var room = await residence.Room(id);
        if (room is null || !await Manages(room.HostelId, actor)) return ServiceResult.Missing();
        if (!Fits(input.Text, 300)) return ServiceResult.Invalid("Enter a room inspection note of up to 300 characters.");
        operations.Add(new RoomLog { RoomId = id, Event = "Inspection", Notes = input.Text.Trim(), ActorId = actor.Id });
        return await Save();
    }

    public async Task<ServiceResult> History(Guid id, CampusActor actor)
    {
        var room = await residence.Room(id);
        return room is null || !await Manages(room.HostelId, actor)
            ? ServiceResult.Missing()
            : ServiceResult.Success(await operations.RoomHistory(id));
    }

    private async Task<bool> Manages(Guid hostelId, CampusActor actor)
    {
        var hostel = await residence.Hostel(hostelId);
        return hostel is not null && (actor.Role == "Admin" || hostel.WardenId == actor.Id);
    }

    private async Task<ServiceResult> Notify(Guid student, string text)
    {
        campus.AddNotice(new Notice { UserId = student, Text = text });
        var result = await Save();
        if (result.Kind == ResultKind.Success) await events.UserChanged(student);
        return result;
    }

    private async Task<ServiceResult> Save() => await campus.Save() == SaveOutcome.Saved
        ? ServiceResult.Success() : ServiceResult.Conflict("The record changed. Refresh and try again.");

    private static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5)).DateTime);

    private static bool Fits(string? value, int max) => value?.Trim().Length is > 0 && value.Trim().Length <= max;
    private static bool Phone(string? value) => Fits(value, 30) && value!.Trim().Count(char.IsDigit) >= 7 &&
        value.Trim().All(ch => char.IsDigit(ch) || ch is '+' or '-' or ' ' or '(' or ')');
}
