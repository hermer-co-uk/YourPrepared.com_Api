namespace Prepper;

internal sealed class NativeInvitationProblemPage : NativeScreen
{
    public NativeInvitationProblemPage(NativeAppNavigator app) : base(app, "Invitation could not be used", "Check the link or ask for a replacement invitation.")
    {
        Body.Add(NativeControls.Text(app.Connection.Message ?? "Invitations can expire or be used once. Ask the person inviting you for a new QR code or link.")); Link("Try another invitation", "/invitation", false);
    }
}
