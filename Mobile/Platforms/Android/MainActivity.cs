using Android.App;
using Android.Content.PM;
using Android.OS;
namespace Prepper;
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter(new[] { Android.Content.Intent.ActionView }, Categories = new[] { Android.Content.Intent.CategoryDefault, Android.Content.Intent.CategoryBrowsable }, DataScheme = "yourprepared", DataHost = "join")]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState) { base.OnCreate(savedInstanceState); HandleInvite(Intent); }
    protected override void OnNewIntent(Android.Content.Intent? intent) { base.OnNewIntent(intent); HandleInvite(intent); }
    private static void HandleInvite(Android.Content.Intent? intent)
    {
        if (intent?.DataString is not { } link) return;
        IPlatformApplication.Current!.Services.GetRequiredService<AppConnection>().OpenInvitation(link);
        // NativeAppNavigator observes the invitation and opens its native confirmation page.
    }
}

