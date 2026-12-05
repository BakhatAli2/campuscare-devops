using Microsoft.AspNetCore.SignalR.Client;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace CampusCare.Shared;
public partial class Dashboard
{
    private static readonly string[] Statuses = ["Pending", "Assigned", "In progress", "Awaiting verification", "Resolved"];
    private string email = "", password = "", name = "", error = "", message = "";
    private string room = "", category = "", description = "", search = "", filter = "", view = "overview";
    private string categoryFilter = "", priority = "Medium", notes = "", question = "", answer = "";
    private string newCategory = "", knowledge = "", staffName = "", staffEmail = "", staffPassword = "";
    private bool register, busy, offline;
    private int rating = 5;
    private DateTime? since;
    private Guid staffId;
    private Ticket? selected;
    private Ticket[] tickets = [];
    private string[] categories = [];
    private StaffChoice[] staffChoices = [];
    private NoticeView[] notices = [];
    private HubConnection? hub;
    private IOfflineStore? Store => Services.GetService<IOfflineStore>();
    private string? Role => Api.Session?.Role is "SuperAdmin" ? "Admin" : Api.Session?.Role;
    private string Title => Role switch { "Admin" => "Hostel maintenance overview", "Staff" => "My jobs", "Warden" => "Residence operations", _ => "Student workspace" };
    private ResidenceOverview? residence;
    private bool dark, navigationOpen;
    private string UserInitial => Api.Session?.Name.Trim().FirstOrDefault() is char first && first != '\0'
        ? char.ToUpperInvariant(first).ToString()
        : "C";
    private string? RoleLabel => Api.Session?.Role switch
    {
        "SuperAdmin" => "Super Admin", "Finance" => "Finance Officer", "Admin" => "Administrator",
        "Staff" => "Technician", _ => Role
    };
    private string PageLabel => view switch
    {
        "overview" when Role == "Admin" => "Executive dashboard",
        "residence" => "Residence portal",
        "allocations" => "Room allocations",
        "maintenance" or "detail" => "Maintenance",
        "announcements" => "Announcements",
        "new" => "Report an issue",
        "residents" => Role == "Student" ? "My profile" : "Residents",
        "passes" => "Visitors & leave",
        "finance" => Role == "Student" ? "My fees" : "Finance",
        "notifications" => "Notifications",
        "assistant" => "Hostel assistant",
        "settings" => "Management",
        _ => Title
    };
    private string topSearch = "";

    private FinanceOverview? finance;
    private DateTimeOffset DashboardMonth =>
        new(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, TimeSpan.Zero);

    private decimal CollectedBetween(DateTimeOffset start, DateTimeOffset end) =>
        finance?.Invoices.SelectMany(invoice => invoice.Payments)
            .Where(payment => payment.Status == "Approved" && payment.ReviewedAt >= start && payment.ReviewedAt < end)
            .Sum(payment => payment.Amount) ?? 0;

    private (string Month, decimal Amount)[] CollectionTrend
    {
        get
        {
            var month = DashboardMonth;
            return Enumerable.Range(-5, 6).Select(offset =>
            {
                var start = month.AddMonths(offset);
                return (start.ToString("MMM"), CollectedBetween(start, start.AddMonths(1)));
            }).ToArray();
        }
    }

    private static string Count(int? value) => value?.ToString("N0") ?? "—";
    private static string Money(decimal value) => $"PKR {value:N0}";

    private (string Label, string Value, string Icon, string Page)[] AdminMetrics
    {
        get
        {
            var capacity = residence?.Rooms.Sum(room => room.Capacity);
            var occupied = residence?.Rooms.Sum(room => room.Occupied);
            var buildings = residence?.Rooms.Where(room => !string.IsNullOrWhiteSpace(room.Building))
                .Select(room => (room.HostelId, room.Building.ToUpperInvariant())).Distinct().Count();
            var month = DashboardMonth;
            return
            [
                ("Registered students", Count(finance?.Students.Length), "♙", "residents"),
                ("Checked-in residents", Count(residence?.Allocations.Count(row => row.Status == "Active" && row.CheckedIn)), "●", "residents"),
                ("Available beds", Count(capacity - occupied), "◌", "residence"),
                ("Bed occupancy", Occupancy, "◔", "residence"),
                ("Pending allocations", Count(residence?.Allocations.Count(row => row.Status == "Pending")), "◷", "allocations"),
                ("Pending complaints", Count(tickets.Count(item => item.Status == "Pending")), "⚒", "pending"),
                ("Collected this month", finance is null ? "—" : Money(CollectedBetween(month, month.AddMonths(1))), "↑", "finance"),
                ("Outstanding fees", finance is null ? "—" : Money(finance.Invoices.Sum(invoice => invoice.Outstanding)), "▤", "finance"),
                ("Hostels", Count(residence?.Hostels.Length), "▤", "residence"),
                ("Buildings with rooms", Count(buildings), "▥", "residence"),
                ("Rooms", Count(residence?.Rooms.Length), "▣", "residence"),
                ("Bed capacity", Count(capacity), "▦", "residence"),
                ("Allocated beds", Count(occupied), "◕", "residence"),
                ("Resolved complaints", Count(tickets.Count(item => item.Status == "Resolved")), "✓", "resolved")
            ];
        }
    }

    private string Occupancy
    {
        get
        {
            if (residence is null) return "—";
            var capacity = residence.Rooms.Sum(room => room.Capacity);
            return capacity == 0 ? "0%" : $"{(double)residence.Rooms.Sum(room => room.Occupied) / capacity:P0}";
        }
    }

    private string StatusRingStyle
    {
        get
        {
            if (tickets.Length == 0) return "";
            var stops = new List<string>();
            var count = 0;
            foreach (var status in Statuses)
            {
                var statusCount = tickets.Count(item => item.Status == status);
                if (statusCount == 0) continue;
                var start = (100d * count / tickets.Length).ToString("0.##", CultureInfo.InvariantCulture);
                count += statusCount;
                var end = (100d * count / tickets.Length).ToString("0.##", CultureInfo.InvariantCulture);
                stops.Add($"{StatusColor(status)} {start}% {end}%");
            }
            return stops.Count == 0 ? "" : $"--ring:conic-gradient({string.Join(", ", stops)})";
        }
    }

    private static string StatusColor(string status) => status switch
    {
        "Pending" => "#ef4444",
        "Assigned" => "#2563eb",
        "In progress" => "#f59e0b",
        "Awaiting verification" => "#8b5cf6",
        _ => "#10b981"
    };

    private void OpenMetric(string page)
    {
        switch (page)
        {
            case "pending": OpenMaintenance("Pending"); break;
            case "resolved": OpenMaintenance("Resolved"); break;
            default: SelectView(page); break;
        }
    }

    private async Task ShowOverview()
    {
        SelectView("overview");
        await Refresh();
    }

    private void OpenMaintenance(string status)
    {
        SelectView("maintenance");
        filter = status;
        search = categoryFilter = "";
        since = null;
    }

    private void SearchRequests()
    {
        OpenMaintenance("");
        search = topSearch.Trim();
    }

    private static string Code(Ticket t) => "CC-" + t.Id.ToString("N")[..6].ToUpperInvariant();
    private IEnumerable<Ticket> Filtered => tickets.Where(t =>
        (filter.Length == 0 || t.Status == filter) &&
        (categoryFilter.Length == 0 || t.Category == categoryFilter) &&
        (since is null || t.Created.LocalDateTime >= since.Value) &&
        $"{t.Description} {t.Room} {Code(t)}".Contains(search, StringComparison.OrdinalIgnoreCase));

    protected override async Task OnInitializedAsync()
    {
        if (Store is { } store && await store.Restore() is { } session)
        {
            Api.Session = session;
            await Refresh();
            await Connect();
        }
    }

    private bool recovery, enterResetCode;
    private string resetCode = "", confirmPassword = "";

    private void ToggleRecovery()
    {
        recovery = !recovery;
        enterResetCode = false;
        password = confirmPassword = resetCode = error = message = "";
    }

    private Task RequestReset() => Run(async () =>
    {
        if (string.IsNullOrWhiteSpace(email)) { error = "Enter your registered email."; return; }
        await Api.Send<object>(HttpMethod.Post, "api/auth/forgot-password", new PasswordResetRequest(email));
        enterResetCode = true;
        message = "If the account can receive recovery email, check your inbox for the reset code.";
    });

    private Task ResetPassword() => Run(async () =>
    {
        if (password != confirmPassword) { error = "The passwords do not match."; return; }
        await Api.Send<object>(HttpMethod.Post, "api/auth/reset-password", new PasswordResetForm(resetCode, password));
        ToggleRecovery();
        message = "Password updated. Sign in with your new password.";
    });

    private Task Login() => Run(async () =>
    {
        Api.Session = await Api.Send<Session>(HttpMethod.Post, register ? "api/auth/register" : "api/auth/login",
            new Credentials(email, password, name));
        password = "";
        if (Store is { } store) await store.Save(Api.Session);
        await Refresh();
        await Connect();
    });

    private async Task Connect()
    {
        if (Api.Session is null) return;
        if (hub is not null) await hub.DisposeAsync();
        hub = new HubConnectionBuilder().WithUrl(new Uri(Api.BaseAddress, "hubs/complaints"),
            options => options.AccessTokenProvider = () => Task.FromResult(Api.Session?.Token))
            .WithAutomaticReconnect().Build();
        hub.On("changed", () => InvokeAsync(async () => { await Refresh(); StateHasChanged(); }));
        hub.Reconnected += _ => InvokeAsync(async () => { await Refresh(); StateHasChanged(); });
        try { await hub.StartAsync(); }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or System.Net.WebSockets.WebSocketException) { }
    }

    private async Task Refresh()
    {
        var session = Api.Session;
        if (session is null) return;
        try
        {
            if (session.Role is "Warden" or "Finance")
            {
                if (view == "overview" && session.Role == "Finance") view = "finance";
                notices = await Api.Get<NoticeView[]>("api/notifications");
                return;
            }
            var path = Role switch { "Admin" => "api/complaints", "Staff" => "api/staff/tasks", _ => "api/complaints/my" };
            var latest = await Api.Get<Ticket[]>(path);
            if (Api.Session != session) return;
            tickets = latest;
            offline = false;
            if (Store is { } store && session.Role == "Student") await store.Write(session.Id, tickets);
            categories = await Api.Get<string[]>("api/categories");
            notices = await Api.Get<NoticeView[]>("api/notifications");
            if (Role == "Admin")
            {
                staffChoices = await Api.Get<StaffChoice[]>("api/users");
                var latestResidence = await Api.Get<ResidenceOverview>("api/residence/");
                if (Api.Session != session) return;
                residence = latestResidence;
                var latestFinance = await Api.Get<FinanceOverview>("api/finance/");
                if (Api.Session != session) return;
                finance = latestFinance;
            }
            UpdateSelected();
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            await SignOut();
            error = "Your session expired. Sign in again.";
        }
        catch (HttpRequestException ex)
        {
            if (ex.StatusCode is null && Store is { } store && session.Role == "Student")
            {
                tickets = await store.Read(session.Id);
                offline = true;
                UpdateSelected();
            }
            else error = ex.Message;
        }
    }

    private void UpdateSelected()
    {
        if (selected is null) return;
        selected = tickets.FirstOrDefault(t => t.Id == selected.Id);
        if (selected is null) SelectView("overview");
    }

    private void SetRoleFilter(string value)
    {
        filter = value;
        search = "";
        categoryFilter = "";
    }

    private void SelectView(string page)
    {
        navigationOpen = false;
        view = page;
        selected = null;
        error = message = "";
    }
    private void Open(Ticket ticket)
    {
        SelectView("detail");
        selected = ticket;
        staffId = Guid.Empty;
        notes = "";
        priority = ticket.Priority;
    }
    private async Task SignOut()
    {
        if (hub is not null)
        {
            var previous = hub;
            hub = null;
            _ = previous.DisposeAsync();
        }
        if (Store is { } store) await store.Save(null);
        Api.Session = null;
        tickets = [];
        residence = null;
        finance = null;
        topSearch = "";
        notices = [];
        categories = [];
        staffChoices = [];
        filter = search = categoryFilter = "";
        since = null;
        offline = false;
        SelectView("overview");
    }

    private Task Create() => Run(async () =>
    {
        await Api.Send<Ticket>(HttpMethod.Post, "api/complaints", new NewComplaint(room, category, description));
        room = category = description = "";
        SelectView("overview");
        await Refresh();
        message = "Complaint submitted.";
    });
    private Task Assign() => Run(async () =>
    {
        await Api.Send<object>(HttpMethod.Put, $"api/complaints/{selected!.Id}/assign", new Assignment(staffId, priority, selected.Version));
        await Refresh();
        message = "Technician assigned.";
    });
    private Task Update(string status, string detail) => Run(async () =>
    {
        await Api.Send<object>(HttpMethod.Put, $"api/complaints/{selected!.Id}/status", new Progress(status, detail, selected.Version));
        notes = "";
        await Refresh();
        message = "Status updated.";
    });
    private Task Rate() => Run(async () =>
    {
        await Api.Send<object>(HttpMethod.Post, $"api/complaints/{selected!.Id}/feedback", new Review(rating, notes));
        await Refresh();
        message = "Feedback saved.";
    });
    private Task Ask() => Run(async () => answer = await Api.Send<string>(HttpMethod.Post, "api/chat/ask", new TextInput(question)) ?? "");
    private Task MarkRead(long id) => Run(async () => { await Api.Send<object>(HttpMethod.Put, $"api/notifications/{id}/read"); await Refresh(); });
    private Task AddCategory() => Run(async () =>
    {
        await Api.Send<object>(HttpMethod.Post, "api/categories", new TextInput(newCategory));
        newCategory = "";
        await Refresh();
        message = "Category added.";
    });
    private Task AddKnowledge() => Run(async () =>
    {
        await Api.Send<object>(HttpMethod.Post, "api/knowledge", new TextInput(knowledge));
        knowledge = "";
        message = "Hostel guidance saved.";
    });
    private Task AddStaff() => Run(async () =>
    {
        await Api.Send<object>(HttpMethod.Post, "api/users/staff", new Credentials(staffEmail, staffPassword, staffName));
        staffName = staffEmail = staffPassword = "";
        await Refresh();
        message = "Staff account created.";
    });
    private Task AddPrivilegedAccount() => Run(async () =>
    {
        var path = accountRole == "Admin" ? "api/users/admins" : "api/users/finance";
        await Api.Send<object>(HttpMethod.Post, path, new Credentials(accountEmail, accountPassword, accountName));
        accountEmail = accountPassword = accountName = "";
        message = "Account created.";
    });
    private string accountRole = "Admin", accountEmail = "", accountName = "", accountPassword = "";
    private async Task Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        error = message = "";
        try { await action(); }
        catch (HttpRequestException ex) { error = ex.Message; }
        finally { busy = false; }
    }
    public async ValueTask DisposeAsync()
    {
        if (hub is not null) await hub.DisposeAsync();
    }
}
