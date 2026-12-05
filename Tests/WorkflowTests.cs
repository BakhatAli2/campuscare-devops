using CampusCare;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit;

public sealed class WorkflowTests
{
    [Theory]
    [InlineData("Assigned", "In progress", "Staff", true)]
    [InlineData("In progress", "Awaiting verification", "Staff", true)]
    [InlineData("Awaiting verification", "Resolved", "Admin", true)]
    [InlineData("Awaiting verification", "In progress", "Admin", true)]
    [InlineData("Pending", "Resolved", "Admin", false)]
    [InlineData("In progress", "Resolved", "Student", false)]
    public void EnforcesTransitions(string from, string to, string role, bool expected) =>
        Assert.Equal(expected, Workflow.Allows(from, to, role));

    [Fact]
    public async Task ComplaintLifecycleAndRecordIsolation()
    {
        var file = Path.Combine(Path.GetTempPath(), $"campuscare-{Guid.NewGuid():N}.db");
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
                host.UseEnvironment("Development").UseSetting("DemoDatabase", $"Data Source={file}"));
            using var student = factory.CreateClient();
            using var admin = factory.CreateClient();
            using var staff = factory.CreateClient();
            using var stranger = factory.CreateClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await student.GetAsync("/api/complaints/my")).StatusCode);
            await Login(student, "student");
            await Login(admin, "admin");
            await Login(staff, "staff");
            var registered = await stranger.PostAsJsonAsync("/api/auth/register",
                new Credentials("stranger@example.test", "Student!2026", "Other Student"));
            var other = await registered.Content.ReadFromJsonAsync<Session>();
            stranger.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", other!.Token);

            var response = await student.PostAsJsonAsync("/api/complaints", new NewComplaint("B-210", "Plumbing", "Sink is leaking"));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var ticket = (await response.Content.ReadFromJsonAsync<Ticket>())!;
            string path = $"/api/complaints/{ticket.Id}";
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/complaints")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await staff.GetAsync(path)).StatusCode);
            var assignees = await admin.GetFromJsonAsync<StaffChoice[]>("/api/users");
            (await admin.PutAsJsonAsync(path + "/assign", new Assignment(Assert.Single(assignees!).Id, "High", 0))).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Conflict, (await staff.PutAsJsonAsync(path + "/status", new Progress("In progress", "", 0))).StatusCode);
            (await staff.PutAsJsonAsync(path + "/status", new Progress("In progress", "Started", 1))).EnsureSuccessStatusCode();
            (await staff.PutAsJsonAsync(path + "/status", new Progress("Awaiting verification", "Replaced the seal", 2))).EnsureSuccessStatusCode();
            (await admin.PutAsJsonAsync(path + "/status", new Progress("Resolved", "Verified", 3))).EnsureSuccessStatusCode();
            (await student.PostAsJsonAsync(path + "/feedback", new Review(5, "Fixed"))).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Conflict, (await student.PostAsJsonAsync(path + "/feedback", new Review(4, "Duplicate"))).StatusCode);
            var final = await student.GetFromJsonAsync<Ticket>(path);
            Assert.Equal("Resolved", final!.Status);
            Assert.Equal(5, final.Rating);
            Assert.Equal(5, final.History.Count);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(file);
        }
    }

    private static async Task Login(HttpClient client, string account)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new Credentials($"{account}@campuscare.test", "CampusCare!2026"));
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<Session>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.Token);
    }
}
