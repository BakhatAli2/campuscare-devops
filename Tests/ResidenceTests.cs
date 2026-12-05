using CampusCare;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

public sealed class ResidenceTests
{
    [Fact]
    public async Task CapacityOwnershipAndTargetedAnnouncementsWorkThroughApi()
    {
        var file = Path.Combine(Path.GetTempPath(), $"campuscare-residence-{Guid.NewGuid():N}.db");
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
                host.UseEnvironment("Development").UseSetting("DemoDatabase", $"Data Source={file}"));
            using var admin = await Login(factory, "admin");
            using var warden = await Login(factory, "warden");
            using var student = await Login(factory, "student");
            using var outsider = await Login(factory, "outsider");
            var wardenHostel = Assert.Single((await Overview(warden)).Hostels);
            var otherRoom = (await Overview(admin)).Rooms.First(room => room.HostelId != wardenHostel.Id);
            (await outsider.PostAsJsonAsync("api/residence/requests", new AllocationForm(otherRoom.Id))).EnsureSuccessStatusCode();
            var outsideRequest = Assert.Single((await Overview(outsider)).Allocations);
            var outOfScope = await warden.PutAsJsonAsync($"api/residence/requests/{outsideRequest.Id}", new DecisionForm("Active", null));
            Assert.Equal(HttpStatusCode.NotFound, outOfScope.StatusCode);
            Assert.Empty((await Overview(student)).Allocations);

            (await admin.PostAsJsonAsync("api/residence/rooms", new RoomForm(wardenHostel.Id, "N-101", 1))).EnsureSuccessStatusCode();
            var room = (await Overview(warden)).Rooms.Single(r => r.Number == "N-101");
            (await student.PostAsJsonAsync("api/residence/requests", new AllocationForm(room.Id))).EnsureSuccessStatusCode();
            var duplicate = await student.PostAsJsonAsync("api/residence/requests", new AllocationForm(room.Id));
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

            using var waiting = await Login(factory, "waiting");
            (await waiting.PostAsJsonAsync("api/residence/requests", new AllocationForm(room.Id))).EnsureSuccessStatusCode();
            var active = Assert.Single((await Overview(student)).Allocations);
            var pending = Assert.Single((await Overview(waiting)).Allocations);
            (await warden.PutAsJsonAsync($"api/residence/requests/{active.Id}", new DecisionForm("Active", null))).EnsureSuccessStatusCode();
            var capacity = await warden.PutAsJsonAsync($"api/residence/requests/{pending.Id}", new DecisionForm("Active", null));
            Assert.Equal(HttpStatusCode.Conflict, capacity.StatusCode);
            Assert.Equal(1, (await Overview(warden)).Rooms.Single(r => r.Id == room.Id).Occupied);

            (await warden.PostAsJsonAsync("api/residence/announcements",
                new BulletinForm(wardenHostel.Id, "Resident briefing", "Meet in the common room."))).EnsureSuccessStatusCode();
            Assert.Contains((await Overview(student)).Announcements, bulletin => bulletin.Title == "Resident briefing");
            Assert.DoesNotContain((await Overview(outsider)).Announcements, bulletin => bulletin.Title == "Resident briefing");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(file);
        }
    }

    private static async Task<ResidenceOverview> Overview(HttpClient client) =>
        (await client.GetFromJsonAsync<ResidenceOverview>("api/residence/"))!;

    private static async Task<HttpClient> Login(WebApplicationFactory<Program> factory, string account)
    {
        var client = factory.CreateClient();
        var action = account is "outsider" or "waiting" ? "register" : "login";
        var response = await client.PostAsJsonAsync($"api/auth/{action}",
            new Credentials($"{account}@campuscare.test", "CampusCare!2026", account));
        response.EnsureSuccessStatusCode();
        var session = (await response.Content.ReadFromJsonAsync<Session>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        return client;
    }
}
