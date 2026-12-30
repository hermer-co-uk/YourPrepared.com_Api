namespace Prepper;

internal sealed class NativeConnectionPage : NativeScreen
{
    public NativeConnectionPage(NativeAppNavigator app) : base(app, "Connection and sync", "Your device session and household stock")
    {
        Body.Add(NativeControls.Text(app.Connection.Active?.Server ?? "Not connected")); Body.Add(NativeControls.Text("An invitation establishes access. Household stock and products are then kept on your phone for offline use.")); Body.Add(Button("Continue", app.HomeAsync));
    }
}
