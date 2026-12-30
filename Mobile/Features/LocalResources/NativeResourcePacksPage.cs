namespace Prepper;

internal sealed class NativeResourcePacksPage : NativeScreen
{
    public NativeResourcePacksPage(NativeAppNavigator app) : base(app, "Resource packs", "Medical, survival and reference material")
    {
        Preview("Pack content and downloads are not available yet."); Body.Add(NativeControls.Text("Your downloaded packs will appear here."));
    }
}
