using CampusCare.Shared;
using Microsoft.AspNetCore.Components.WebView.Maui;

namespace CampusCare.Mobile;
public static class MauiProgram
{
#if ANDROID
    private const string DefaultApiOrigin = "http://10.0.2.2:5080/";
#else
    private const string DefaultApiOrigin = "http://localhost:5080/";
#endif

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<CampusMobileApp>();
        builder.Services.AddMauiBlazorWebView();
        var server = Environment.GetEnvironmentVariable("CAMPUSCARE_API") ?? DefaultApiOrigin;
#if ANDROID && !DEBUG
        if (!Uri.TryCreate(server, UriKind.Absolute, out var origin) || origin.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Configure the deployed HTTPS API origin for the Android release.");
#endif
        builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(server.TrimEnd('/') + "/") });
        builder.Services.AddScoped<ApiClient>();
        builder.Services.AddSingleton<IOfflineStore, OfflineStore>();
        return builder.Build();
    }
}
public sealed class CampusMobileApp : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var web = new BlazorWebView { HostPage = "wwwroot/index.html" };
        web.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(Dashboard) });
        return new Window(new ContentPage { Content = web });
    }
}
