namespace Prepper;

internal sealed class NativeSignInPage : NativeScreen
{
    public NativeSignInPage(NativeAppNavigator app) : base(app, "Sign in", "Primary account access")
    {
        Preview("Sign-in integration is pending. Use an invitation for working app access. No credentials are sent or saved here.");
        Field("Server", NativeControls.Input("https://your-server", keyboard: Keyboard.Url)); Field("Email or username", NativeControls.Input("Email or username")); Field("Password", new Entry { IsPassword = true });
        Body.Add(new Button { Text = "Sign in", IsEnabled = false }); foreach (var provider in new[] { "Google", "Apple", "Facebook" }) Body.Add(new Button { Text = "Continue with " + provider, IsEnabled = false }); Link("Join by invitation", "/invitation");
    }
}
