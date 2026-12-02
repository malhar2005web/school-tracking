using Microsoft.Extensions.Logging;
using SchoolTrack.ParentApp.Services;
using SchoolTrack.DriverApp.Services;
using SchoolTrack.Admin.Services;
using SchoolTrack.Shared.Configuration;
#if ANDROID || WINDOWS || IOS || MACCATALYST
using ZXing.Net.Maui.Controls;
#endif

namespace SchoolTrack.ParentApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
#if ANDROID || WINDOWS || IOS || MACCATALYST
            .UseBarcodeReader()
#endif
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

        builder.Services.AddMauiBlazorWebView();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        // Shared configurable API endpoint state (persisted in MAUI Preferences)
#if ANDROID || WINDOWS || IOS || MACCATALYST
        const string defaultApiUrl = "http://173.249.59.181/";
        if (!Preferences.Default.Get("ST_ApiMigratedV2", false))
        {
            Preferences.Default.Set("ST_ApiBaseUrl", defaultApiUrl);
            Preferences.Default.Set("ST_ApiMigratedV2", true);
        }
        var savedUrl = Preferences.Default.Get("ST_ApiBaseUrl", defaultApiUrl);
#else
        var savedUrl = "http://173.249.59.181/";
#endif
        var endpointState = new BackendEndpointState(savedUrl);
        builder.Services.AddSingleton(endpointState);

        // HTTP Client
        builder.Services.AddScoped(sp => new HttpClient
        {
            BaseAddress = endpointState.BaseUri,
            Timeout = TimeSpan.FromSeconds(15)
        });

        // 1. Parent App Services
        builder.Services.AddSingleton<ParentAuthState>();
        builder.Services.AddSingleton<IParentApiClient, ParentApiClient>();
        builder.Services.AddSingleton<ParentTrackingHubService>();
        builder.Services.AddSingleton<IParentNotificationService, ParentNotificationService>();

        // 2. Driver App Services
        builder.Services.AddSingleton<DriverAuthState>();
        builder.Services.AddSingleton<IDriverApiClient, DriverApiClient>();
        builder.Services.AddSingleton<DriverTrackingHubService>();
        builder.Services.AddSingleton<IDriverNotificationService, DriverNotificationService>();
        builder.Services.AddSingleton<IBarcodeScannerService, BarcodeScannerService>();
        builder.Services.AddSingleton<OfflineBarcodeQueueService>();

        // 3. Admin Portal Services
        builder.Services.AddSingleton<AdminAuthStateProvider>();
        builder.Services.AddSingleton<IApiClient, ApiClient>();
        builder.Services.AddSingleton<LiveFleetTrackingService>();

        return builder.Build();
    }
}
