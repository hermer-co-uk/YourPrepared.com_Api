namespace Prepper;

internal sealed class NativeJoinSetupPage : NativeScreen
{
    public NativeJoinSetupPage(NativeAppNavigator app) : base(app, "Finish connecting", "Set up household access and choose your offline resources.") { }
    protected override async Task LoadAsync()
    {
        if (App.Connection.Active?.MembershipKnown != true) await App.Connection.RefreshMembershipAsync();
        Render();
    }
    private void Render()
    {
        Body.Clear(); var active = App.Connection.Active;
        Body.Add(NativeControls.Text(active?.Server ?? "No server connected"));
        if (active?.HouseholdId is null)
        {
            if (active?.Account?.CanCreateHousehold == true) { var name = NativeControls.Input("Household name"); Field("Your household", name); Body.Add(Button("Create household", async () => { await App.Connection.CreateHouseholdAsync(name.Text ?? ""); Render(); })); }
            else Body.Add(NativeControls.Text("Ask the household owner to assign you to a household, then retry."));
            Body.Add(Button("Retry connection", async () => { await App.Connection.RefreshMembershipAsync(); Render(); }, true));
        }
        else
        {
            Body.Add(NativeControls.Text(active.HouseholdName ?? "Your household", true));
            if (!active.MapsReviewed) Body.Add(Button("Choose offline maps", () => Navigation.PushAsync(new NativeMapDownloadsPage(App, setup: true))));
            else Body.Add(Button("Choose local resources", () => Navigation.PushAsync(new NativeDownloadsPage(App, setup: true))));
            Link("Explore locations, vehicles and people setup", "/onboarding/locations");
        }
        Body.Add(Button("Device settings and reset", App.Device.OpenSettingsAsync, true));
    }
}
