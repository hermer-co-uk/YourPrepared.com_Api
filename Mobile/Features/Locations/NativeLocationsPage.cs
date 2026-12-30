namespace Prepper;

internal sealed class NativeLocationsPage : NativeScreen
{
    private readonly bool vehicles;
    public NativeLocationsPage(NativeAppNavigator app, bool vehicles = false) : base(app, vehicles ? "Vehicles" : "Locations and vehicles", "Fixed places, mobile stashes and vehicles") { this.vehicles = vehicles; }
    protected override async Task LoadAsync()
    {
        await App.Workspace.LoadAsync(); Body.Clear(); Link("Add location", "/locations/new", false); Link("Add vehicle", "/vehicles/new");
        foreach (var place in App.Workspace.Data.Locations.Where(p => !vehicles || p.Kind == "vehicle")) { Body.Add(NativeControls.Card(NativeControls.Text(place.Name, true), NativeControls.Text(place.Kind + " · Local preview"), Button("Open location", () => App.OpenAsync("/locations/" + place.Id), true))); }
        foreach (var place in App.Session.Data.Lots.Where(v => v.AvailableQuantity > 0).Select(v => v.Location ?? "Unspecified location").Distinct().Where(v => !App.Workspace.Data.Locations.Any(p => p.Name == v))) { Body.Add(Button(place + " · Synced stock", () => App.OpenAsync("/locations/" + Uri.EscapeDataString(place)), true)); }
        if (App.Workspace.Data.Locations.Length == 0) Body.Add(NativeControls.Text("Add your fixed places and vehicles before assigning people."));
    }
}
