namespace CampusCare;
public record Credentials(string Email, string Password, string? Name = null);
public record Session(Guid Id, string Name, string Role, string Token);
public record NewComplaint(string Room, string Category, string Description);
public record StaffChoice(Guid Id, string Name);
public record Assignment(Guid StaffId, string Priority, int Version);
public record Progress(string Status, string Notes, int Version);
public record Review(int Rating, string Comment);
public record TextInput(string Text);
public record History(string Status, string Notes, DateTimeOffset At);
public record Ticket(Guid Id, string Room, string Category, string Description, string Status,
    string Priority, string? Suggestion, string? Assignee, int Version, DateTimeOffset Created,
    IReadOnlyList<History> History, int? Rating);
public static class Workflow
{
    public static bool Allows(string from, string to, string role) => (from, to, role) switch
    {
        ("Assigned", "In progress", "Staff") => true,
        ("In progress", "Awaiting verification", "Staff") => true,
        ("Awaiting verification", "Resolved", "Admin") => true,
        ("Awaiting verification", "In progress", "Admin") => true,
        _ => false
    };
}

public record PasswordResetRequest(string Email);
public record PasswordResetForm(string Code, string Password);
