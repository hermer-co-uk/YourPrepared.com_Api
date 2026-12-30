namespace Prepper;

internal sealed class NativeHouseholdsPage : NativeScreen
{
    public NativeHouseholdsPage(NativeAppNavigator app) : base(app, "Households", "Switch between your saved connections.") { }
    protected override Task LoadAsync() { Body.Clear(); foreach (var session in App.Connection.Sessions) { var current = session.Id == App.Connection.Active?.Id; Body.Add(NativeControls.Card(NativeControls.Text(session.HouseholdName ?? "Household", true), NativeControls.Text(session.Server), Button(current ? "Current household" : "Use this household", async () => { if (!current) { await App.Connection.SelectAsync(session.Id); await App.HomeAsync(); } }, true))); } Link("Join another household", "/invitation"); return Task.CompletedTask; }
}
