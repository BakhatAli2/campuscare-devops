using CampusCare;
using System.ComponentModel.DataAnnotations;

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string Hash { get; set; } = "";
    public string Role { get; set; } = "Student";
}
public sealed class Complaint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid? StaffId { get; set; }
    public string Room { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string Priority { get; set; } = "Medium";
    public string? Suggestion { get; set; }
    public DateTimeOffset Created { get; set; } = DateTimeOffset.UtcNow;
    [ConcurrencyCheck] public int Version { get; set; }
    public int? Rating { get; set; }
    public string? Comment { get; set; }
    public List<StatusEvent> Events { get; set; } = [];
    public void Record(string notes) => Events.Add(new() { Status = Status, Notes = notes });
    public Ticket View(string? assignee) => new(Id, Room, Category, Description, Status, Priority,
        Suggestion, assignee, Version, Created,
        Events.OrderBy(e => e.At).Select(e => new History(e.Status, e.Notes, e.At)).ToArray(), Rating);
}
public sealed class StatusEvent
{
    public int Id { get; set; }
    public Guid ComplaintId { get; set; }
    public string Status { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class Category
{
    [Key] public string Name { get; set; } = "";
}
public sealed class Knowledge
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
}
public sealed class Notice
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public string Text { get; set; } = "";
    public bool Read { get; set; }
}
