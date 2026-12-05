using CampusCare;

public record CampusActor(Guid Id, string Role);
public record NoticeView(long Id, Guid UserId, string Text, bool Read);
public record StatusCount(string Status, int Count);
public record CategoryCount(string Category, int Count);

public enum ResultKind { Success, Created, Invalid, Unauthorized, Missing, Conflict }
public enum SaveOutcome { Saved, Conflict }

public sealed record ServiceResult(ResultKind Kind, object? Value = null, string? Location = null)
{
    public static ServiceResult Success(object? value = null) => new(ResultKind.Success, value);
    public static ServiceResult Created(string location, object value) => new(ResultKind.Created, value, location);
    public static ServiceResult Invalid(string? message = null) => new(ResultKind.Invalid, message);
    public static ServiceResult Unauthorized() => new(ResultKind.Unauthorized);
    public static ServiceResult Missing() => new(ResultKind.Missing);
    public static ServiceResult Conflict(string? message = null) => new(ResultKind.Conflict, message);
}

public interface ITokenIssuer
{
    Session Issue(User user);
}

public interface ICampusEvents
{
    Task Publish(Complaint complaint);
    Task UserChanged(Guid userId);
    Task StaffDashboardChanged(CancellationToken cancellationToken);
}

public interface ICampusRepository
{
    Task<bool> EmailExists(string email);
    Task<User?> UserByEmail(string email);
    void AddUser(User user);
    Task<bool> IsStaff(Guid id);
    Task<string?> StaffName(Guid? id);
    Task<IReadOnlyList<StaffChoice>> Staff();

    Task<bool> CategoryExists(string name);
    Task<IReadOnlyList<string>> Categories();
    void AddCategory(string name);

    Task<Complaint?> FindComplaint(Guid id);
    Task<Complaint?> VisibleComplaint(Guid id, CampusActor actor, bool includeHistory = false);
    Task<IReadOnlyList<Complaint>> Complaints(CampusActor actor, string? status, string? category);
    void AddComplaint(Complaint complaint);

    Task<IReadOnlyList<NoticeView>> Notifications(Guid userId);
    Task<Notice?> Notice(long id, Guid userId);
    void AddNotice(Notice notice);

    Task<IReadOnlyList<Knowledge>> KnowledgeDocuments(CancellationToken token);
    void AddKnowledge(string text);
    Task<IReadOnlyList<StatusCount>> Summary();
    Task<IReadOnlyList<CategoryCount>> ByCategory();
    Task<SaveOutcome> Save(CancellationToken token = default);
}
