using CampusCare;
using Microsoft.EntityFrameworkCore;

public sealed class HostelOperationsRepository(CampusDb db) : IHostelOperationsRepository
{
    public Task<bool> IsStudent(Guid id) => db.Users.AnyAsync(user => user.Id == id && user.Role == "Student");

    public Task<ResidentProfile?> Profile(Guid studentId) => db.Set<ResidentProfile>().FindAsync(studentId).AsTask();

    public Task<Guid?> ActiveHostel(Guid studentId) =>
        (from allocation in db.Set<Allocation>()
         join room in db.Set<ResidenceRoom>() on allocation.RoomId equals room.Id
         where allocation.StudentId == studentId && allocation.Status == "Active"
         select (Guid?)room.HostelId).SingleOrDefaultAsync();

    public async Task<ResidentView[]> Residents(CampusActor actor)
    {
        var students = db.Users.AsNoTracking().Where(user => user.Role == "Student");
        if (actor.Role == "Student") students = students.Where(user => user.Id == actor.Id);
        var assigned = from allocation in db.Set<Allocation>().AsNoTracking()
                       join room in db.Set<ResidenceRoom>().AsNoTracking() on allocation.RoomId equals room.Id
                       join hostel in db.Set<Hostel>().AsNoTracking() on room.HostelId equals hostel.Id
                       where allocation.Status == "Active" && (actor.Role != "Warden" || hostel.WardenId == actor.Id)
                       select new { allocation.StudentId, Hostel = hostel.Name, Room = room.Number };
        var query = from student in students
                    join place in assigned on student.Id equals place.StudentId into places
                    from place in places.DefaultIfEmpty()
                    join profile in db.Set<ResidentProfile>().AsNoTracking() on student.Id equals profile.StudentId into profiles
                    from profile in profiles.DefaultIfEmpty()
                    where actor.Role != "Warden" || place.Room != null
                    orderby student.Name
                    select new ResidentView(student.Id, student.Name, student.Email, place.Hostel, place.Room,
                        profile == null ? null : new ProfileForm(profile.Department, profile.Semester, profile.Phone,
                            profile.Guardian, profile.EmergencyPhone));
        return await query.ToArrayAsync();
    }

    public async Task<PassView[]> Passes(CampusActor actor)
    {
        var passes = from pass in db.Set<ResidencePass>().AsNoTracking()
                     join hostel in db.Set<Hostel>().AsNoTracking() on pass.HostelId equals hostel.Id
                     join student in db.Users.AsNoTracking() on pass.StudentId equals student.Id
                     where (actor.Role != "Warden" || hostel.WardenId == actor.Id)
                          && (actor.Role != "Student" || pass.StudentId == actor.Id)
                     select new { pass, hostel.Name, Student = student.Name };
        var rows = await passes.ToArrayAsync();
        return rows.OrderByDescending(row => row.pass.CreatedAt).Select(row => new PassView(row.pass.Id,
            row.Student, row.Name, row.pass.Kind, row.pass.Details, row.pass.Contact, row.pass.Start,
            row.pass.End, row.pass.Status, row.pass.Decision, row.pass.EntryAt, row.pass.ExitAt)).ToArray();
    }

    public Task<ResidencePass?> Pass(Guid id) => db.Set<ResidencePass>().FindAsync(id).AsTask();
    public Task<bool> HasCheckIn(Guid allocationId) =>
        db.Set<RoomLog>().AnyAsync(log => log.AllocationId == allocationId && log.Event == "Check-in");

    public async Task<RoomLogView[]> RoomHistory(Guid roomId)
    {
        var logs = from log in db.Set<RoomLog>().AsNoTracking()
                   join source in db.Set<ResidenceRoom>().AsNoTracking() on log.RoomId equals source.Id
                   join destination in db.Set<ResidenceRoom>().AsNoTracking() on log.DestinationId equals (Guid?)destination.Id into destinations
                   from destination in destinations.DefaultIfEmpty()
                   where log.RoomId == roomId || log.DestinationId == roomId
                   select new RoomLogView(source.Number, destination.Number, log.Event, log.Notes, log.At);
        return (await logs.ToArrayAsync()).OrderByDescending(row => row.At).ToArray();
    }

    public void Add(ResidentProfile profile) => db.Add(profile);
    public void Add(ResidencePass pass) => db.Add(pass);
    public void Add(RoomLog entry) => db.Add(entry);
}
