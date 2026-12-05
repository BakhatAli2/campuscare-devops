using CampusCare;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

public sealed class PasswordRecoveryTests
{
    [Theory]
    [InlineData("student")]
    [InlineData("admin")]
    [InlineData("warden")]
    [InlineData("finance")]
    [InlineData("staff")]
    [InlineData("superadmin")]
    public async Task CanResetPasswordOnce(string account)
    {
        var file = Path.Combine(Path.GetTempPath(), $"campuscare-reset-{Guid.NewGuid():N}.db");
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
                host.UseEnvironment("Development").UseSetting("DemoDatabase", $"Data Source={file}"));
            using var client = factory.CreateClient();
            using var scope = factory.Services.CreateScope();
            var email = $"{account}@campuscare.test";
            var user = await scope.ServiceProvider.GetRequiredService<CampusDb>().Users.AsNoTracking()
                .SingleAsync(row => row.Email == email);
            var stamp = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user.Hash)));
            var protector = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("CampusCare.PasswordReset.v1").ToTimeLimitedDataProtector();
            var payload = JsonSerializer.Serialize(new { user.Id, Stamp = stamp });
            var code = protector.Protect(payload, TimeSpan.FromMinutes(20));
            var expired = protector.Protect(payload, DateTimeOffset.UtcNow.AddMinutes(-1));
            var newPassword = "Updated-CampusCare-2026";
            var path = "/api/auth/reset-password";
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, new PasswordResetForm(expired, newPassword))).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(path, new PasswordResetForm(code, newPassword))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, new PasswordResetForm(code, newPassword))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new Credentials(email, "CampusCare!2026"))).StatusCode);
            var login = await client.PostAsJsonAsync("/api/auth/login", new Credentials(email, newPassword));
            login.EnsureSuccessStatusCode();
            Assert.Equal(user.Role, (await login.Content.ReadFromJsonAsync<Session>())!.Role);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(file);
        }
    }
}
