using CampusCare;
using Microsoft.EntityFrameworkCore;

public sealed class ResidenceRepository(CampusDb db) : IResidenceRepository
{
    public Task<Hostel?> Hostel(Guid id) => db.Set<Hostel>().SingleOrDefaultAsync(h => h.Id == id);
    public Task<ResidenceRoom?> Room(Guid id) => db.Set<ResidenceRoom>().SingleOrDefaultAsync(r => r.Id == id);
    public Task<Allocation?> Allocation(Guid id) => db.Set<Allocation>().SingleOrDefaultAsync(a => a.Id == id);
    public Task<bool> IsWarden(Guid id) => db.Users.AnyAsync(u => u.Id == id && u.Role == "Warden");
    public Task<int> Occupied(Guid roomId) => db.Set<Allocation>().CountAsync(a => a.RoomId == roomId && a.Status == "Active");
    public Task<bool> HasOpenAllocation(Guid studentId) => db.Set<Allocation>()
        .AnyAsync(a => a.StudentId == studentId && (a.Status == "Pending" || a.Status == "Active"));

    public void Add(Hostel hostel) => db.Add(hostel);
    public void Add(ResidenceRoom room) => db.Add(room);
    public void Add(Allocation request) => db.Add(request);
    public void Add(Bulletin bulletin) => db.Add(bulletin);

    public async Task<ResidenceOverview> Overview(CampusActor actor)
    {
        var hostels = db.Set<Hostel>().AsNoTracking();
        if (actor.Role == "Warden") hostels = hostels.Where(h => h.WardenId == actor.Id);
        var rooms = from room in db.Set<ResidenceRoom>().AsNoTracking()
                    join hostel in hostels on room.HostelId equals hostel.Id
                    orderby hostel.Code, room.Number
                    select new RoomView(room.Id, hostel.Id, hostel.Name, room.Number, room.Capacity,
                        db.Set<Allocation>().Count(a => a.RoomId == room.Id && a.Status == "Active"),
                        room.Building, room.Floor, room.RoomType);
        var requests = db.Set<Allocation>().AsNoTracking();
        if (actor.Role == "Student") requests = requests.Where(a => a.StudentId == actor.Id);
        var allocations = await (from request in requests
                                 join room in db.Set<ResidenceRoom>() on request.RoomId equals room.Id
                                 join hostel in hostels on room.HostelId equals hostel.Id
                                 join student in db.Users on request.StudentId equals student.Id
                                 select new AllocationView(request.Id, student.Name, hostel.Name, room.Number,
                                     request.Status, request.Decision, request.Created,
                                     db.Set<RoomLog>().Any(log => log.AllocationId == request.Id && log.Event == "Check-in"))).ToListAsync();
        var bulletinQuery = db.Set<Bulletin>().AsNoTracking();
        if (actor.Role == "Warden")
            bulletinQuery = bulletinQuery.Where(b => b.HostelId == null || hostels.Any(h => h.Id == b.HostelId));
        if (actor.Role == "Student")
            bulletinQuery = bulletinQuery.Where(b => b.HostelId == null ||
                (from allocation in requests
                 join room in db.Set<ResidenceRoom>() on allocation.RoomId equals room.Id
                 where allocation.Status == "Active" && room.HostelId == b.HostelId
                 select allocation.Id).Any());
        var announcements = await bulletinQuery.ToArrayAsync();
        var wardens = actor.Role == "Admin"
            ? await db.Users.Where(u => u.Role == "Warden").OrderBy(u => u.Name)
                .Select(u => new StaffChoice(u.Id, u.Name)).ToArrayAsync()
            : [];
        return new(await hostels.OrderBy(h => h.Code).ToArrayAsync(), await rooms.ToArrayAsync(),
            allocations.OrderByDescending(a => a.Created).ToArray(), announcements.OrderByDescending(b => b.Published).ToArray(), wardens);
    }
}
