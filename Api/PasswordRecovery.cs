using CampusCare;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

public sealed class PasswordRecovery(CampusDb db, IPasswordHasher<User> hasher,
    IDataProtectionProvider protection, IConfiguration settings, ILogger<PasswordRecovery> logger)
{
    private sealed record ResetGrant(Guid Id, string Stamp);
    private ITimeLimitedDataProtector Protector => protection.CreateProtector("CampusCare.PasswordReset.v1").ToTimeLimitedDataProtector();
    private static string Stamp(string hash) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash)));
    private const string Invalid = "The reset code is invalid, expired or already used.";

    public async Task<IResult> Request(PasswordResetRequest input, CancellationToken cancellation)
    {
        var host = settings["Smtp:Host"];
        var sender = settings["Smtp:From"];
        if (string.IsNullOrWhiteSpace(host) || !MailAddress.TryCreate(sender, out var from))
            return Results.Json("Password reset email is currently unavailable.", statusCode: 503);

        var email = input.Email?.Trim().ToLowerInvariant();
        // The same response is returned whether the account exists or delivery succeeds.
        var user = email is { Length: > 0 and <= 254 }
            ? await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Email == email, cancellation)
            : null;
        if (user is not null && MailAddress.TryCreate(user.Email, out var recipient))
        {
            var code = Protector.Protect(JsonSerializer.Serialize(new ResetGrant(user.Id, Stamp(user.Hash))), TimeSpan.FromMinutes(20));
            using var message = new MailMessage(from, recipient)
            {
                Subject = "CampusCare password reset",
                Body = $"Copy this code into the CampusCare reset form. It expires in 20 minutes.\n\n{code}\n\nIf you did not request this, you can ignore this email."
            };
            using var smtp = new SmtpClient(host, settings.GetValue("Smtp:Port", 587)) { EnableSsl = true };
            if (settings["Smtp:Username"] is { Length: > 0 } username)
                smtp.Credentials = new NetworkCredential(username, settings["Smtp:Password"]);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(TimeSpan.FromSeconds(10));
            try { await smtp.SendMailAsync(message, deadline.Token); }
            catch (Exception ex) when (ex is SmtpException or OperationCanceledException)
            {
                logger.LogWarning("CampusCare reset email delivery failed ({ErrorType}).", ex.GetType().Name);
            }
        }
        return Results.Accepted();
    }

    public async Task<IResult> Reset(PasswordResetForm input, CancellationToken cancellation)
    {
        if (input.Password is not { Length: >= 10 and <= 128 })
            return Results.BadRequest("Enter a new password of 10 to 128 characters.");
        if (input.Code is not { Length: > 0 and <= 1024 }) return Results.BadRequest(Invalid);

        ResetGrant? grant;
        try { grant = JsonSerializer.Deserialize<ResetGrant>(Protector.Unprotect(input.Code.Trim())); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        {
            return Results.BadRequest(Invalid);
        }
        if (grant is null) return Results.BadRequest(Invalid);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Id == grant.Id, cancellation);
        if (user is null || Stamp(user.Hash) != grant.Stamp) return Results.BadRequest(Invalid);
        var hash = hasher.HashPassword(user, input.Password);
        var changed = await db.Users.Where(row => row.Id == user.Id && row.Hash == user.Hash)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Hash, hash), cancellation);
        return changed == 1 ? Results.NoContent() : Results.BadRequest(Invalid);
    }
}
