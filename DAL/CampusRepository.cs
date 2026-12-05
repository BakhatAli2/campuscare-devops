using CampusCare;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;

public sealed class CampusRepository(CampusDb db) : ICampusRepository
{
    public Task<bool> EmailExists(string email) => db.Users.AnyAsync(user => user.Email == email);
    public Task<User?> UserByEmail(string email) => db.Users.SingleOrDefaultAsync(user => user.Email == email);
    public void AddUser(User user) => db.Users.Add(user);
    public Task<bool> IsStaff(Guid id) => db.Users.AnyAsync(user => user.Id == id && user.Role == "Staff");

    public Task<string?> StaffName(Guid? id) => db.Users.Where(user => user.Id == id && user.Role == "Staff")
        .Select(user => user.Name).SingleOrDefaultAsync();

    public async Task<IReadOnlyList<StaffChoice>> Staff() => await db.Users
        .Where(user => user.Role == "Staff").OrderBy(user => user.Name)
        .Select(user => new StaffChoice(user.Id, user.Name)).ToListAsync();

    public Task<bool> CategoryExists(string name) => db.Categories.AnyAsync(category => category.Name == name);
    public async Task<IReadOnlyList<string>> Categories() => await db.Categories
        .OrderBy(category => category.Name).Select(category => category.Name).ToListAsync();
    public void AddCategory(string name) => db.Categories.Add(new Category { Name = name });

    public async Task<Complaint?> FindComplaint(Guid id) => await db.Complaints.FindAsync(id);

    public Task<Complaint?> VisibleComplaint(Guid id, CampusActor actor, bool includeHistory = false)
    {
        var query = VisibleTo(actor);
        if (includeHistory)
            query = query.AsNoTracking().Include(complaint => complaint.Events);
        return query.SingleOrDefaultAsync(complaint => complaint.Id == id);
    }

    public async Task<IReadOnlyList<Complaint>> Complaints(CampusActor actor, string? status, string? category)
    {
        var query = VisibleTo(actor).AsNoTracking();
        if (!string.IsNullOrEmpty(status))
            query = query.Where(complaint => complaint.Status == status);
        if (!string.IsNullOrEmpty(category))
            query = query.Where(complaint => complaint.Category == category);
        return await query.Include(complaint => complaint.Events).ToListAsync();
    }

    public void AddComplaint(Complaint complaint) => db.Complaints.Add(complaint);
    public async Task<IReadOnlyList<NoticeView>> Notifications(Guid userId) => await db.Notices
        .Where(notice => notice.UserId == userId).OrderByDescending(notice => notice.Id).Take(50)
        .Select(notice => new NoticeView(notice.Id, notice.UserId, notice.Text, notice.Read)).ToListAsync();
    public Task<Notice?> Notice(long id, Guid userId) =>
        db.Notices.SingleOrDefaultAsync(notice => notice.Id == id && notice.UserId == userId);
    public void AddNotice(Notice notice) => db.Notices.Add(notice);

    public async Task<IReadOnlyList<Knowledge>> KnowledgeDocuments(CancellationToken token) =>
        await db.Documents.AsNoTracking().ToListAsync(token);
    public void AddKnowledge(string text) => db.Documents.Add(new Knowledge { Text = text });

    public async Task<IReadOnlyList<StatusCount>> Summary() => await db.Complaints.GroupBy(complaint => complaint.Status)
        .Select(group => new StatusCount(group.Key, group.Count())).ToListAsync();
    public async Task<IReadOnlyList<CategoryCount>> ByCategory() => await db.Complaints.GroupBy(complaint => complaint.Category)
        .Select(group => new CategoryCount(group.Key, group.Count())).ToListAsync();

    public async Task<SaveOutcome> Save(CancellationToken token = default)
    {
        try
        {
            await db.SaveChangesAsync(token);
            return SaveOutcome.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            return SaveOutcome.Conflict;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } ||
            exception.InnerException is SqliteException { SqliteExtendedErrorCode: 1555 or 2067 })
        {
            return SaveOutcome.Conflict;
        }
    }

    private IQueryable<Complaint> VisibleTo(CampusActor actor) => actor.Role switch
    {
        "Admin" => db.Complaints,
        "Staff" => db.Complaints.Where(complaint => complaint.StaffId == actor.Id),
        "Student" => db.Complaints.Where(complaint => complaint.StudentId == actor.Id),
        _ => db.Complaints.Where(complaint => false)
    };
}
