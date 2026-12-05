using Microsoft.AspNetCore.SignalR;

public sealed class SignalRCampusEvents(IHubContext<ComplaintHub> hub) : ICampusEvents
{
    public Task Publish(Complaint ticket)
    {
        var users = new List<string> { ticket.StudentId.ToString() };
        if (ticket.StaffId is Guid staff) users.Add(staff.ToString());
        return Task.WhenAll(hub.Clients.Group("wardens").SendAsync("changed"), hub.Clients.Users(users).SendAsync("changed"));
    }
    public Task UserChanged(Guid userId) => hub.Clients.User(userId.ToString()).SendAsync("changed");
    public Task StaffDashboardChanged(CancellationToken cancellationToken) =>
        hub.Clients.Group("wardens").SendAsync("changed", cancellationToken);
}

public sealed class ComplaintHub : Hub
{
    public override Task OnConnectedAsync() => Context.User!.IsInRole("Admin") || Context.User.IsInRole("SuperAdmin")
        ? Groups.AddToGroupAsync(Context.ConnectionId, "wardens") : Task.CompletedTask;
}

