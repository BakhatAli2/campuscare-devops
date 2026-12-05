using CampusCare;

public interface IResidenceRepository
{
    Task<ResidenceOverview> Overview(CampusActor actor);
    Task<Hostel?> Hostel(Guid id);
    Task<bool> IsWarden(Guid id);
    Task<ResidenceRoom?> Room(Guid id);
    Task<int> Occupied(Guid roomId);
    Task<bool> HasOpenAllocation(Guid studentId);
    Task<Allocation?> Allocation(Guid id);
    void Add(Hostel hostel);
    void Add(ResidenceRoom room);
    void Add(Allocation request);
    void Add(Bulletin bulletin);
}

public sealed class ResidenceService(IResidenceRepository residence, ICampusRepository campus, ICampusEvents events, IHostelOperationsRepository operations)
{
    public Task<ResidenceOverview> Overview(CampusActor actor) => residence.Overview(actor);

    public Task<ServiceResult> AddHostel(HostelForm input) => SaveHostel(null, input);

    public Task<ServiceResult> UpdateHostel(Guid id, HostelForm input) => SaveHostel(id, input);

    private async Task<ServiceResult> SaveHostel(Guid? id, HostelForm input)
    {
        if (!Fits(input.Code, 12) || !Fits(input.Name, 80) || input.Policy?.Length > 1600 ||
            input.ResidenceType is not ("General" or "Men" or "Women") ||
            (input.WardenId is Guid warden && !await residence.IsWarden(warden)))
            return ServiceResult.Invalid("Enter a hostel code, name, residence type and valid warden.");
        var hostel = id is Guid existingId ? await residence.Hostel(existingId) : new Hostel();
        if (hostel is null) return ServiceResult.Missing();
        hostel.Code = input.Code.Trim().ToUpperInvariant();
        hostel.Name = input.Name.Trim();
        hostel.WardenId = input.WardenId;
        hostel.ResidenceType = input.ResidenceType;
        hostel.Policy = input.Policy?.Trim() ?? "";
        if (id is null) residence.Add(hostel);
        return await Save();
    }

    public async Task<ServiceResult> AddRoom(RoomForm input)
    {
        if (await residence.Hostel(input.HostelId) is null) return ServiceResult.Missing();
        var room = new ResidenceRoom { HostelId = input.HostelId };
        var update = new RoomUpdate(input.Number, input.Capacity, input.Building, input.Floor, input.RoomType);
        if (!ApplyRoomUpdate(room, update)) return InvalidRoom();
        residence.Add(room);
        return await Save();
    }

    public async Task<ServiceResult> UpdateRoom(Guid id, RoomUpdate input)
    {
        var room = await residence.Room(id);
        if (room is null) return ServiceResult.Missing();
        if (!ApplyRoomUpdate(room, input)) return InvalidRoom();
        if (await residence.Occupied(id) > input.Capacity)
            return ServiceResult.Conflict("Capacity cannot be lower than the number of occupied beds.");
        room.Version++;
        return await Save();
    }

    private static bool ApplyRoomUpdate(ResidenceRoom room, RoomUpdate input)
    {
        if (!Fits(input.Number, 24) || input.Capacity is < 1 or > 30 ||
            input.Building?.Length > 80 || input.Floor?.Length > 24 || input.RoomType?.Length > 40)
            return false;
        room.Number = input.Number.Trim().ToUpperInvariant();
        room.Capacity = input.Capacity;
        room.Building = input.Building?.Trim() ?? "";
        room.Floor = input.Floor?.Trim() ?? "";
        room.RoomType = input.RoomType?.Trim() ?? "";
        return true;
    }

    private static ServiceResult InvalidRoom() =>
        ServiceResult.Invalid("Enter a room number, a capacity between 1 and 30, and valid location details.");

    public async Task<ServiceResult> Request(AllocationForm input, CampusActor actor)
    {
        var room = await residence.Room(input.RoomId);
        if (room is null) return ServiceResult.Missing();
        if (await residence.HasOpenAllocation(actor.Id)) return ServiceResult.Conflict("You already have a pending request or active allocation.");
        if (await residence.Occupied(room.Id) >= room.Capacity) return ServiceResult.Conflict("This room is full.");
        residence.Add(new Allocation { RoomId = room.Id, StudentId = actor.Id });
        return await Save();
    }

    public async Task<ServiceResult> Decide(Guid id, DecisionForm input, CampusActor actor)
    {
        var request = await residence.Allocation(id);
        if (request is null) return ServiceResult.Missing();
        var room = await residence.Room(request.RoomId);
        var hostel = room is null ? null : await residence.Hostel(room.HostelId);
        if (room is null || hostel is null || (actor.Role == "Warden" && hostel.WardenId != actor.Id))
            return ServiceResult.Missing();

        var allowed = (request.Status, input.Status) is ("Pending", "Active" or "Rejected") or ("Active", "Completed");
        if (!allowed) return ServiceResult.Conflict("Refresh the allocation before making a decision.");
        if (input.Reason?.Length > 300 || (input.Status == "Rejected" && !Fits(input.Reason, 300)))
            return ServiceResult.Invalid("Enter a decision reason of up to 300 characters.");
        if (input.Status == "Active" && await residence.Occupied(room.Id) >= room.Capacity)
            return ServiceResult.Conflict("This room is full.");

        room.Version++;
        request.Status = input.Status;
        request.Decision = input.Reason?.Trim();
        if (input.Status == "Completed")
        {
            operations.Add(new RoomLog
            {
                RoomId = room.Id, AllocationId = request.Id, ActorId = actor.Id,
                Event = await operations.HasCheckIn(request.Id) ? "Check-out" : "Release"
            });
        }
        campus.AddNotice(new Notice { UserId = request.StudentId, Text = $"Room {room.Number} allocation: {request.Status}." });
        var result = await Save();
        if (result.Kind == ResultKind.Success) await events.UserChanged(request.StudentId);
        return result;
    }

    public async Task<ServiceResult> Publish(BulletinForm input, CampusActor actor)
    {
        if (!Fits(input.Title, 100) || !Fits(input.Body, 1600))
            return ServiceResult.Invalid("Enter an announcement title and message.");
        var hostel = input.HostelId is Guid id ? await residence.Hostel(id) : null;
        if ((input.HostelId.HasValue && hostel is null) || (actor.Role == "Warden" && hostel?.WardenId != actor.Id))
            return ServiceResult.Missing();
        residence.Add(new Bulletin { HostelId = input.HostelId, Title = input.Title.Trim(), Body = input.Body.Trim() });
        return await Save();
    }

    private async Task<ServiceResult> Save() => await campus.Save() == SaveOutcome.Saved
        ? ServiceResult.Success() : ServiceResult.Conflict("The record already exists or was updated. Refresh and try again.");

    private static bool Fits(string? value, int maximum) => value?.Trim().Length is > 0 && value.Trim().Length <= maximum;
}
