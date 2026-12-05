namespace CampusCare;

public sealed class ResidentProfile
{
    public Guid StudentId { get; set; }
    public string Department { get; set; } = "";
    public int Semester { get; set; }
    public string Phone { get; set; } = "";
    public string Guardian { get; set; } = "";
    public string EmergencyPhone { get; set; } = "";
}

public sealed class ResidencePass
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid HostelId { get; set; }
    public string Kind { get; set; } = "";
    public string Details { get; set; } = "";
    public string Contact { get; set; } = "";
    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }
    public string Status { get; set; } = "Pending";
    public string? Decision { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EntryAt { get; set; }
    public DateTimeOffset? ExitAt { get; set; }
}

public sealed class RoomLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    public Guid? DestinationId { get; set; }
    public Guid? AllocationId { get; set; }
    public Guid ActorId { get; set; }
    public string Event { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

public record ProfileForm(string Department, int Semester, string Phone, string Guardian, string EmergencyPhone);
public record ResidentView(Guid Id, string Name, string Email, string? Hostel, string? Room, ProfileForm? Profile);
public record PassForm(string Kind, string Details, string Contact, DateOnly Start, DateOnly End);
public record PassDecision(string Action, string? Reason);
public record PassView(Guid Id, string Name, string Hostel, string Kind, string Details, string Contact,
    DateOnly Start, DateOnly End, string Status, string? Decision, DateTimeOffset? EntryAt, DateTimeOffset? ExitAt);
public record RoomMovement(Guid DestinationId, string Reason);
public record RoomLogView(string Room, string? Destination, string Event, string Notes, DateTimeOffset At);
