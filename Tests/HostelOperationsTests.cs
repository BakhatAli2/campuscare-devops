using CampusCare;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

public sealed class HostelOperationsTests
{
    [Fact]
    public async Task ScopedRequestsAndRoomOperationsWorkThroughApi()
    {
        var path = Path.Combine(Path.GetTempPath(), $"campuscare-operations-{Guid.NewGuid():N}.db");
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
                host.UseEnvironment("Development").UseSetting("DemoDatabase", $"Data Source={path}"));
            using var admin = await Login(factory, "admin");
            using var student = await Login(factory, "student");
            using var warden = await Login(factory, "warden");
            using var outside = await Login(factory, "visitor-test-outsider", register: true);
            const string residence = "api/residence/";
            const string operations = residence + "operations/";
            var inventory = (await admin.GetFromJsonAsync<ResidenceOverview>(residence))!;
            var north = inventory.Rooms.Where(room => room.Hostel == "North Residence").ToArray();
            var south = inventory.Rooms.Single(room => room.Hostel == "South Residence");
            var northHostel = inventory.Hostels.Single(hostel => hostel.Name == "North Residence");
            var settings = new HostelForm(northHostel.Code, northHostel.Name, northHostel.WardenId, "Women", "Quiet hours start at 10 PM.");
            Assert.Equal(HttpStatusCode.Forbidden, (await warden.PutAsJsonAsync(residence + $"hostels/{northHostel.Id}", settings)).StatusCode);
            (await admin.PutAsJsonAsync(residence + $"hostels/{northHostel.Id}", settings)).EnsureSuccessStatusCode();
            var roomSettings = new RoomUpdate(north[0].Number, north[0].Capacity, "Block B", "2", "Shared");
            (await admin.PutAsJsonAsync(residence + $"rooms/{north[0].Id}", roomSettings)).EnsureSuccessStatusCode();
            var roster = (await admin.GetFromJsonAsync<ResidenceOverview>(residence))!;
            Assert.Equal("Women", roster.Hostels.Single(hostel => hostel.Id == northHostel.Id).ResidenceType);
            Assert.Equal("Quiet hours start at 10 PM.", roster.Hostels.Single(hostel => hostel.Id == northHostel.Id).Policy);
            Assert.Equal("Block B", roster.Rooms.Single(room => room.Id == north[0].Id).Building);
            var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5)).DateTime);
            var visitor = new PassForm("Visitor", "Family visit", "03001234567", today, today);
            Assert.Equal(HttpStatusCode.Conflict, (await student.PostAsJsonAsync(operations + "passes", visitor)).StatusCode);

            var profile = new ProfileForm("Computer Science", 3, "03001234567", "Ayesha", "03111234567");
            (await student.PutAsJsonAsync(operations + "profile", profile)).EnsureSuccessStatusCode();
            var own = Assert.Single((await student.GetFromJsonAsync<ResidentView[]>(operations + "residents"))!);
            Assert.Equal(profile, own.Profile);
            var updatePath = operations + $"residents/{own.Id}/profile";
            Assert.Equal(HttpStatusCode.Forbidden, (await warden.PutAsJsonAsync(updatePath, profile)).StatusCode);
            var updated = profile with { Semester = 4 };
            (await admin.PutAsJsonAsync(updatePath, updated)).EnsureSuccessStatusCode();
            var updatedSelf = Assert.Single((await student.GetFromJsonAsync<ResidentView[]>(operations + "residents"))!);
            Assert.Equal(4, updatedSelf.Profile!.Semester);
            Assert.Empty((await warden.GetFromJsonAsync<ResidentView[]>(operations + "residents"))!);

            (await student.PostAsJsonAsync(residence + "requests", new AllocationForm(north[0].Id))).EnsureSuccessStatusCode();
            var overview = (await student.GetFromJsonAsync<ResidenceOverview>(residence))!;
            var allocation = Assert.Single(overview.Allocations);
            (await warden.PutAsJsonAsync(residence + $"requests/{allocation.Id}", new DecisionForm("Active", null))).EnsureSuccessStatusCode();
            Assert.Single((await warden.GetFromJsonAsync<ResidentView[]>(operations + "residents"))!);

            (await student.PostAsJsonAsync(operations + "passes", visitor)).EnsureSuccessStatusCode();
            var visit = Assert.Single((await warden.GetFromJsonAsync<PassView[]>(operations + "passes"))!);
            var decision = operations + $"passes/{visit.Id}";
            Assert.Empty((await outside.GetFromJsonAsync<PassView[]>(operations + "passes"))!);
            Assert.Equal(HttpStatusCode.Forbidden, (await outside.PutAsJsonAsync(decision, new PassDecision("Approved", null))).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await warden.PutAsJsonAsync(decision, new PassDecision("Entered", null))).StatusCode);
            foreach (var action in new[] { "Approved", "Entered", "Exited" })
                (await warden.PutAsJsonAsync(decision, new PassDecision(action, null))).EnsureSuccessStatusCode();
            var completed = Assert.Single((await student.GetFromJsonAsync<PassView[]>(operations + "passes"))!);
            Assert.Equal("Exited", completed.Status);
            Assert.NotNull(completed.EntryAt);
            Assert.NotNull(completed.ExitAt);

            (await student.PostAsJsonAsync(operations + "passes",
                new PassForm("Leave", "Family event", "03111234567", today.AddDays(1), today.AddDays(2)))).EnsureSuccessStatusCode();
            var leave = (await warden.GetFromJsonAsync<PassView[]>(operations + "passes"))!.Single(row => row.Kind == "Leave");
            Assert.Equal(HttpStatusCode.BadRequest,
                (await warden.PutAsJsonAsync(operations + $"passes/{leave.Id}", new PassDecision("Rejected", null))).StatusCode);
            (await warden.PutAsJsonAsync(operations + $"passes/{leave.Id}", new PassDecision("Rejected", "Dates overlap orientation.")))
                .EnsureSuccessStatusCode();

            var roomPath = operations + $"allocations/{allocation.Id}";
            (await warden.PostAsync(roomPath + "/check-in", null)).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Conflict, (await warden.PostAsync(roomPath + "/check-in", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await warden.PostAsJsonAsync(roomPath + "/transfer", new RoomMovement(south.Id, "Out of scope"))).StatusCode);
            (await warden.PostAsJsonAsync(roomPath + "/transfer", new RoomMovement(north[1].Id, "Closer to common room")))
                .EnsureSuccessStatusCode();
            overview = (await student.GetFromJsonAsync<ResidenceOverview>(residence))!;
            Assert.Equal(0, overview.Rooms.Single(row => row.Id == north[0].Id).Occupied);
            Assert.Equal(1, overview.Rooms.Single(row => row.Id == north[1].Id).Occupied);
            Assert.Equal(north[1].Number, Assert.Single(overview.Allocations).Room);

            var inspect = operations + $"rooms/{north[1].Id}";
            Assert.Equal(HttpStatusCode.NotFound, (await warden.GetAsync(operations + $"rooms/{south.Id}/history")).StatusCode);
            (await warden.PostAsJsonAsync(inspect + "/inspections", new TextInput("Window lock checked."))).EnsureSuccessStatusCode();
            (await warden.PutAsJsonAsync(residence + $"requests/{allocation.Id}", new DecisionForm("Completed", null))).EnsureSuccessStatusCode();
            var logs = (await warden.GetFromJsonAsync<RoomLogView[]>(inspect + "/history"))!;
            Assert.Contains(logs, row => row.Event == "Transfer" && row.Destination == north[1].Number);
            Assert.Contains(logs, row => row.Event == "Inspection" && row.Notes == "Window lock checked.");
            Assert.Contains(logs, row => row.Event == "Check-out");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    private static async Task<HttpClient> Login(WebApplicationFactory<Program> factory, string account, bool register = false)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(register ? "api/auth/register" : "api/auth/login",
            new Credentials(account + "@campuscare.test", "CampusCare!2026", account));
        response.EnsureSuccessStatusCode();
        var session = (await response.Content.ReadFromJsonAsync<Session>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        return client;
    }
}
