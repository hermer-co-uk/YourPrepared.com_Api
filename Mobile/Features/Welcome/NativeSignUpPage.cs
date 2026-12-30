namespace Prepper;

internal sealed class NativeSignUpPage : NativeScreen
{
    public NativeSignUpPage(NativeAppNavigator app) : base(app, "Join the community", "Create a primary account, then set up your household.")
    {
        Preview("Registration is a screen preview. No credentials are saved or sent.");
        Field("Email", NativeControls.Input("Email", keyboard: Keyboard.Email));
        Field("Password", new Entry { IsPassword = true, Placeholder = "Password" }); Field("Confirm password", new Entry { IsPassword = true, Placeholder = "Confirm password" });
        foreach (var provider in new[] { "Google", "Apple", "Facebook" }) Body.Add(new Button { Text = "Continue with " + provider, IsEnabled = false });
        Link("Preview household setup", "/onboarding/household", false); Link("Have an invitation?", "/invitation");
    }
}
