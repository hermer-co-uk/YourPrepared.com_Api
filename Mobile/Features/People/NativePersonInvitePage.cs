namespace Prepper;

internal sealed class NativePersonInvitePage : NativeScreen
{
    private readonly string? id;
    public NativePersonInvitePage(NativeAppNavigator app, string? id = null) : base(app, "Invite a person", "Generate or regenerate an invitation without an email address.") { this.id = id; }
    protected override async Task LoadAsync() { await App.Workspace.LoadAsync(); Body.Clear(); Preview("App-generated invitations are not connected. Generate real invitations in server administration for now."); var people = App.Workspace.Data.People; Field("Person", NativeControls.Choice("Person", people.Select(p => p.Name), people.FirstOrDefault(p => p.Id == id)?.Name)); Body.Add(NativeControls.Notice("The invitation QR code will appear here.")); foreach (var label in new[] { "Generate invitation", "Regenerate invitation", "Share invitation link" }) Body.Add(new Button { Text = label, IsEnabled = false }); }
}
