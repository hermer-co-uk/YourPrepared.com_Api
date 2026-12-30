using PrepperApiModels;
namespace Prepper;

internal sealed class NativeInvitationPage : NativeScreen
{
    private readonly Entry link = NativeControls.Input("Paste invitation link");
    private readonly VerticalStackLayout details = new() { Spacing = 12 };
    private InvitationPreview? preview;
    private string? invitationKey;
    public NativeInvitationPage(NativeAppNavigator app) : base(app, "Join by invitation", "Scan a QR code or paste the link shared with you.")
    {
        Body.Add(Button("Scan invitation QR code", async () => { if (await App.Device.ScanInvitationAsync() is { } value) { App.Connection.OpenInvitation(value); await LoadAsync(); } }));
        Field("Invitation link", link);
        Body.Add(Button("Preview invitation", async () => { App.Connection.OpenInvitation(link.Text ?? ""); link.Text = ""; await LoadAsync(); }));
        Body.Add(details);
        Body.Add(Button("Cancel", async () => { App.Connection.CancelJoin(); await App.HomeAsync(); }, true));
    }
    public void RequestRefresh() => _ = Run(LoadAsync);
    protected override async Task LoadAsync()
    {
        if (App.Connection.PendingInvite is not { } invitation) { details.Clear(); preview = null; invitationKey = null; Status(App.Connection.Message); return; }
        var key = invitation.Server.AbsoluteUri + "|" + invitation.Token;
        if (invitationKey == key && preview is not null) return;
        invitationKey = key; preview = null; details.Clear();
        details.Add(NativeControls.Text("Server: " + invitation.Server));
        if (invitation.Server.Scheme == "http") details.Add(NativeControls.Text("This server uses HTTP. Only continue on a network you trust."));
        preview = await App.Connection.PreviewAsync();
        if (App.Connection.PendingInvite != invitation) { preview = null; await LoadAsync(); return; }
        details.Add(NativeControls.Card(NativeControls.Text("Join as " + preview.Name, true), NativeControls.Text("Permissions: " + NativeControls.RoleTitle(preview.Role)), NativeControls.Text(string.Join(", ", preview.Households))));
        details.Add(Button("Accept invitation", async () => { if (App.Connection.PendingInvite != invitation) throw new InvalidOperationException("The invitation changed. Preview it again before accepting."); await App.Connection.AcceptAsync(); await App.HomeAsync(); }));
    }
    protected override void OnDisappearing() { base.OnDisappearing(); if (!Navigation.NavigationStack.Contains(this) && App.Connection.PendingInvite is not null) App.Connection.CancelJoin(); }
    protected override bool OnBackButtonPressed() { App.Connection.CancelJoin(); return base.OnBackButtonPressed(); }
}




