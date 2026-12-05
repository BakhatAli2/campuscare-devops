using CampusCare;
using System.Security.Claims;

public static class CampusEndpoints
{
    public static void MapCampusEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        var finance = api.MapGroup("/finance");
        finance.MapGet("/", (ClaimsPrincipal user, FinanceService service) => service.Overview(Actor(user)))
            .RequireAuthorization(policy => policy.RequireRole("Student", "Finance", "Admin", "SuperAdmin"));
        finance.MapPost("/fees", async (FeeForm input, FinanceService service) => Http(await service.CreateFee(input)))
            .RequireAuthorization(policy => policy.RequireRole("Finance", "SuperAdmin"));
        finance.MapPost("/invoices", async (InvoiceForm input, FinanceService service) => Http(await service.CreateInvoice(input)))
            .RequireAuthorization(policy => policy.RequireRole("Finance", "SuperAdmin"));
        finance.MapPost("/invoices/bulk", async (BulkInvoiceForm input, FinanceService service) => Http(await service.CreateInvoices(input)))
            .RequireAuthorization(policy => policy.RequireRole("Finance", "SuperAdmin"));
        finance.MapPost("/invoices/{id:guid}/payments", async (Guid id, PaymentForm input, ClaimsPrincipal user, FinanceService service) =>
            Http(await service.Submit(id, input, Actor(user))))
            .RequireAuthorization(policy => policy.RequireRole("Student", "Finance", "SuperAdmin"));
        finance.MapPut("/invoices/{id:guid}/payments/{paymentId:guid}", async (Guid id, Guid paymentId,
            PaymentDecision input, ClaimsPrincipal user, FinanceService service) =>
            Http(await service.Decide(id, paymentId, input, Actor(user))))
            .RequireAuthorization(policy => policy.RequireRole("Finance", "SuperAdmin"));
        finance.MapGet("/invoices/{id:guid}/payments/{paymentId:guid}/receipt", async (Guid id, Guid paymentId,
            ClaimsPrincipal user, FinanceService service) =>
        {
            var receipt = await service.Receipt(id, paymentId, Actor(user));
            return receipt is null ? Results.NotFound() : Results.Ok(new FinanceDownload(
                $"campuscare-receipt-{paymentId:N}.pdf", Convert.ToBase64String(FeeReceiptPdf.Generate(receipt))));
        }).RequireAuthorization(policy => policy.RequireRole("Student", "Finance", "Admin", "SuperAdmin"));
        finance.MapGet("/reports/invoices", async (ClaimsPrincipal user, FinanceService service) =>
        {
            var overview = await service.Overview(Actor(user));
            return new FinanceDownload("campuscare-invoices.xlsx", Convert.ToBase64String(FinanceSpreadsheet.Generate(overview.Invoices)));
        }).RequireAuthorization(policy => policy.RequireRole("Finance", "Admin", "SuperAdmin"));
        var residence = api.MapGroup("/residence");
        residence.MapGet("/", (ClaimsPrincipal user, ResidenceService service) => service.Overview(Actor(user)))
            .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin", "Warden", "Student"));
        residence.MapPost("/hostels", async (HostelForm input, ResidenceService service) =>
            Http(await service.AddHostel(input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        residence.MapPut("/hostels/{id:guid}", async (Guid id, HostelForm input, ResidenceService service) =>
            Http(await service.UpdateHostel(id, input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        residence.MapPost("/rooms", async (RoomForm input, ResidenceService service) =>
            Http(await service.AddRoom(input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        residence.MapPost("/requests", async (AllocationForm input, ClaimsPrincipal user, ResidenceService service) =>
            Http(await service.Request(input, Actor(user)))).RequireAuthorization(p => p.RequireRole("Student"));
        residence.MapPut("/requests/{id:guid}", async (Guid id, DecisionForm input, ClaimsPrincipal user, ResidenceService service) =>
            Http(await service.Decide(id, input, Actor(user)))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin", "Warden"));
        residence.MapPost("/announcements", async (BulletinForm input, ClaimsPrincipal user, ResidenceService service) =>
            Http(await service.Publish(input, Actor(user)))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin", "Warden"));
        var operations = residence.MapGroup("/operations");
        operations.MapGet("/residents", (ClaimsPrincipal user, HostelOperationsService service) => service.Residents(Actor(user)))
            .RequireAuthorization(p => p.RequireRole("Student", "Admin", "SuperAdmin", "Warden"));
        operations.MapPut("/profile", async (ProfileForm input, ClaimsPrincipal user, HostelOperationsService service) =>
            Http(await service.SaveProfile(Actor(user).Id, input))).RequireAuthorization(p => p.RequireRole("Student"));
        operations.MapPut("/residents/{id:guid}/profile", async (Guid id, ProfileForm input, HostelOperationsService service) =>
            Http(await service.SaveProfile(id, input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        operations.MapGet("/passes", (ClaimsPrincipal user, HostelOperationsService service) => service.Passes(Actor(user)))
            .RequireAuthorization(p => p.RequireRole("Student", "Admin", "SuperAdmin", "Warden"));
        operations.MapPost("/passes", async (PassForm input, ClaimsPrincipal user, HostelOperationsService service) =>
            Http(await service.RequestPass(input, Actor(user)))).RequireAuthorization(p => p.RequireRole("Student"));
        var managers = operations.MapGroup("").RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin", "Warden"));
        managers.MapPut("/passes/{id:guid}", async (Guid id, PassDecision input, ClaimsPrincipal user, HostelOperationsService service) =>
            Http(await service.DecidePass(id, input, Actor(user))));
        managers.MapPost("/allocations/{id:guid}/transfer", async (Guid id, RoomMovement input, ClaimsPrincipal user, HostelOperationsService service) =>
            Http(await service.Transfer(id, input, Actor(user))));
        managers.MapPost("/allocations/{id:guid}/check-in", async (Guid id, ClaimsPrincipal user, HostelOperationsService service) =>
            Http(await service.CheckIn(id, Actor(user))));
        managers.MapGet("/rooms/{id:guid}/history", async (Guid id, ClaimsPrincipal user, HostelOperationsService service) =>
            Http(await service.History(id, Actor(user))));
        managers.MapPost("/rooms/{id:guid}/inspections", async (Guid id, TextInput input, ClaimsPrincipal user, HostelOperationsService service) =>
            Http(await service.Inspect(id, input, Actor(user))));
        residence.MapPut("/rooms/{id:guid}", async (Guid id, RoomUpdate input, ResidenceService service) =>
            Http(await service.UpdateRoom(id, input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapPost("/auth/forgot-password", (PasswordResetRequest input, PasswordRecovery recovery, CancellationToken cancellation) =>
            recovery.Request(input, cancellation)).AllowAnonymous().RequireRateLimiting("auth");
        api.MapPost("/auth/reset-password", (PasswordResetForm input, PasswordRecovery recovery, CancellationToken cancellation) =>
            recovery.Reset(input, cancellation)).AllowAnonymous().RequireRateLimiting("auth");
        api.MapPost("/auth/register", async (Credentials input, CampusService service) =>
            Http(await service.Register(input))).AllowAnonymous().RequireRateLimiting("auth");
        api.MapPost("/auth/login", async (Credentials input, CampusService service) =>
            Http(await service.Login(input))).AllowAnonymous().RequireRateLimiting("auth");
        api.MapGet("/auth/me", (ClaimsPrincipal user) => new { Id = Actor(user).Id, Name = user.Identity!.Name, Role = user.FindFirstValue(ClaimTypes.Role) });
        api.MapGet("/categories", (CampusService service) => service.Categories());
        api.MapPost("/categories", async (TextInput input, CampusService service) =>
            Http(await service.AddCategory(input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapGet("/users", (CampusService service) => service.Staff()).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapPost("/users/staff", async (Credentials input, CampusService service) =>
            Http(await service.AddStaff(input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapPost("/users/students", async (Credentials input, CampusService service) =>
            Http(await service.AddStaff(input, "Student"))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapPost("/users/admins", async (Credentials input, CampusService service) =>
            Http(await service.AddStaff(input, "Admin"))).RequireAuthorization(p => p.RequireRole("SuperAdmin"));
        api.MapPost("/users/finance", async (Credentials input, CampusService service) =>
            Http(await service.AddStaff(input, "Finance"))).RequireAuthorization(p => p.RequireRole("SuperAdmin"));
        api.MapPost("/users/wardens", async (Credentials input, CampusService service) =>
            Http(await service.AddStaff(input, "Warden"))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapGet("/complaints", List).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapGet("/complaints/my", List).RequireAuthorization(p => p.RequireRole("Student"));
        api.MapGet("/staff/tasks", List).RequireAuthorization(p => p.RequireRole("Staff"));
        api.MapGet("/complaints/{id:guid}", async (Guid id, ClaimsPrincipal user, CampusService service) =>
            Http(await service.Detail(id, Actor(user))));
        api.MapPost("/complaints", async (NewComplaint input, ClaimsPrincipal user, CampusService service) =>
            Http(await service.Create(input, Actor(user)))).RequireAuthorization(p => p.RequireRole("Student"));
        api.MapPut("/complaints/{id:guid}/assign", async (Guid id, Assignment input, CampusService service) =>
            Http(await service.Assign(id, input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapPut("/complaints/{id:guid}/status", async (Guid id, Progress input, ClaimsPrincipal user, CampusService service) =>
            Http(await service.SetStatus(id, input, Actor(user)))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin", "Staff"));
        api.MapPost("/complaints/{id:guid}/feedback", async (Guid id, Review input, ClaimsPrincipal user, CampusService service) =>
            Http(await service.Feedback(id, input, Actor(user)))).RequireAuthorization(p => p.RequireRole("Student"));
        api.MapGet("/notifications", (ClaimsPrincipal user, CampusService service) => service.Notifications(Actor(user)));
        api.MapPut("/notifications/{id:long}/read", async (long id, ClaimsPrincipal user, CampusService service) =>
            Http(await service.ReadNotice(id, Actor(user))));
        api.MapPost("/chat/ask", async (TextInput input, CampusService service, CancellationToken token) =>
            Http(await service.Ask(input, token)));
        api.MapPost("/knowledge", async (TextInput input, CampusService service) =>
            Http(await service.AddKnowledge(input))).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapGet("/dashboard/summary", (CampusService service) => service.Summary()).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
        api.MapGet("/dashboard/by-category", (CampusService service) => service.ByCategory()).RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
    }

    private static Task<IReadOnlyList<Ticket>> List(ClaimsPrincipal user, CampusService service, string? status, string? category, DateTimeOffset? since) =>
        service.List(Actor(user), status, category, since);

    private static CampusActor Actor(ClaimsPrincipal user) =>
        new(Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),
            user.IsInRole("SuperAdmin") ? "Admin" : user.FindFirstValue(ClaimTypes.Role)!);

    private static IResult Http(ServiceResult result) => result.Kind switch
    {
        ResultKind.Success => result.Value is null ? Results.Ok() : Results.Ok(result.Value),
        ResultKind.Created => Results.Created(result.Location!, result.Value),
        ResultKind.Invalid => Results.BadRequest(result.Value),
        ResultKind.Unauthorized => Results.Unauthorized(),
        ResultKind.Missing => Results.NotFound(),
        ResultKind.Conflict => Results.Conflict(result.Value),
        _ => throw new InvalidOperationException("Unknown service result.")
    };
}
