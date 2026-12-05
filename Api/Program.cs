using CampusCare;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.Channels;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
var settings = builder.Configuration;
var secret = settings["Jwt:Key"];
if (secret is null && builder.Environment.IsDevelopment())
    secret = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
if (Encoding.UTF8.GetByteCount(secret ?? "") < 32)
    throw new InvalidOperationException("Set Jwt__Key to at least 32 bytes.");
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret!));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new()
    {
        ValidateIssuer = true, ValidIssuer = "CampusCare",
        ValidateAudience = true, ValidAudience = "CampusCare",
        IssuerSigningKey = key, ValidateIssuerSigningKey = true,
        ValidateLifetime = true
    };
    options.Events = new()
    {
        OnMessageReceived = context =>
        {
            if (context.HttpContext.Request.Path.StartsWithSegments("/hubs/complaints") &&
                context.Request.Query.TryGetValue("access_token", out var token))
                context.Token = token;
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new() { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddSignalR();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<HostelAssistant>();
builder.Services.AddScoped<ICampusRepository, CampusRepository>();
builder.Services.AddScoped<CampusService>();
builder.Services.AddScoped<PasswordRecovery>();
builder.Services.AddScoped<IResidenceRepository, ResidenceRepository>();
builder.Services.AddScoped<ResidenceService>();
builder.Services.AddScoped<IHostelOperationsRepository, HostelOperationsRepository>();
builder.Services.AddScoped<HostelOperationsService>();
builder.Services.AddScoped<IFinanceRepository, FinanceRepository>();
builder.Services.AddScoped<FinanceService>();
builder.Services.AddSingleton<ICampusEvents, SignalRCampusEvents>();
builder.Services.AddSingleton<ITokenIssuer>(new JwtTokenIssuer(key));
builder.Services.AddSingleton(Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true }));
builder.Services.AddHostedService<ClassificationWorker>();
CampusStorage.Configure(builder.Services, settings, builder.Environment.IsDevelopment());
var app = builder.Build();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await CampusStorage.Initialize(services.GetRequiredService<CampusDb>(),
        services.GetRequiredService<IPasswordHasher<User>>(), settings, app.Environment.IsDevelopment());
}
app.MapCampusEndpoints();
app.MapHub<ComplaintHub>("/hubs/complaints").RequireAuthorization();
app.MapFallbackToFile("index.html");
app.MapGet("/healthz", () => Results.Ok("ok"));
app.Run();

public partial class Program { }
