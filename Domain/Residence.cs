namespace CampusCare;

public sealed class Hostel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public Guid? WardenId { get; set; }
    public string ResidenceType { get; set; } = "General";
    public string Policy { get; set; } = "";
}

public sealed class ResidenceRoom
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HostelId { get; set; }
    public string Number { get; set; } = "";
    public int Capacity { get; set; }
    public string Building { get; set; } = "";
    public string Floor { get; set; } = "";
    public string RoomType { get; set; } = "";
    public int Version { get; set; }
}

public sealed class Allocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    public Guid StudentId { get; set; }
    public string Status { get; set; } = "Pending";
    public string? Decision { get; set; }
    public DateTimeOffset Created { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Bulletin
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? HostelId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTimeOffset Published { get; set; } = DateTimeOffset.UtcNow;
}

public record HostelForm(string Code, string Name, Guid? WardenId, string ResidenceType = "General", string Policy = "");
public record RoomForm(Guid HostelId, string Number, int Capacity, string Building = "", string Floor = "", string RoomType = "");
public record RoomUpdate(string Number, int Capacity, string Building = "", string Floor = "", string RoomType = "");
public record AllocationForm(Guid RoomId);
public record DecisionForm(string Status, string? Reason);
public record BulletinForm(Guid? HostelId, string Title, string Body);
public record RoomView(Guid Id, Guid HostelId, string Hostel, string Number, int Capacity, int Occupied, string Building = "", string Floor = "", string RoomType = "");
public record AllocationView(Guid Id, string Student, string Hostel, string Room, string Status, string? Decision, DateTimeOffset Created, bool CheckedIn = false);
public record ResidenceOverview(Hostel[] Hostels, RoomView[] Rooms, AllocationView[] Allocations, Bulletin[] Announcements, StaffChoice[] Wardens);
