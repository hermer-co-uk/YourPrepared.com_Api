using Microsoft.Extensions.Logging;

using ZXing.Net.Maui.Controls;
#if ANDROID
using BarcodeScanning;
#endif

namespace Prepper
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseBarcodeReader()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

#if ANDROID
            builder.UseBarcodeScanning();
#endif
            // The mobile entry is native. Razor screens remain as inactive website references.
            builder.Services.AddSingleton<IDeviceSessionStorage, SecureDeviceSessionStorage>();
            builder.Services.AddSingleton(services => new AppConnection(services.GetRequiredService<IDeviceSessionStorage>(), new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) }));
            builder.Services.AddSingleton(services => new OfflineMapService(services.GetRequiredService<AppConnection>(), Path.Combine(FileSystem.AppDataDirectory, "local-resources", "maps")));
            builder.Services.AddSingleton(services => new ScreenWorkspace(services.GetRequiredService<AppConnection>(), Path.Combine(FileSystem.AppDataDirectory, "screen-drafts")));
            builder.Services.AddSingleton(services => new CashClient(services.GetRequiredService<AppConnection>(), Path.Combine(FileSystem.AppDataDirectory, "cash-totals")));
            builder.Services.AddSingleton<MobileAppResetService>();
            builder.Services.AddSingleton<DeviceCaptureService>();
            builder.Services.AddSingleton<StashUiSession>();
            builder.Services.AddSingleton<NativeAppNavigator>();
            builder.Services.AddSingleton<LocalProductPhotoStore>();

#if DEBUG
    		builder.Logging.AddDebug();

#endif

            return builder.Build();
        }
    }
}



