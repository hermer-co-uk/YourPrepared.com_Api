namespace Prepper;

internal sealed class NativeWelcomePage : NativeScreen
{
    public NativeWelcomePage(NativeAppNavigator app) : base(app, "Welcome to YourPrepared", "Prepare together, wherever you keep your supplies.")
    {
        Body.Add(NativeControls.Notice("If someone sent you an invitation link, open it now, or scan their QR code below."));
        Link("Sign up to the community", "/sign-up", false); Link("Sign in", "/sign-in"); Link("Scan or paste an invitation", "/invitation"); Link("Connect to my own server", "/connect-server");
        Link("Screen guide", "/screens");
        if (app.Connection.Active is not null) Body.Add(Button("Back to my household", app.HomeAsync));
        Body.Add(Button("Device settings and reset", app.Device.OpenSettingsAsync, true));
    }
}
