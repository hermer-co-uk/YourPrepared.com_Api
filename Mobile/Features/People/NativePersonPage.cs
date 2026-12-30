using PrepperApiModels;
namespace Prepper;

internal sealed class NativePersonPage : NativeScreen
{
    private string? id; private readonly Entry name = NativeControls.Input("Name or nickname"), days = NativeControls.Input("Optional schedule across locations");
    private readonly Picker age = NativeControls.Choice("Adult or child", ["Adult", "Child"], "Adult"), role = NativeControls.Choice("Permissions", ["Full Control", "Read Only", "Stash Consumer"], "Stash Consumer");
    private readonly HashSet<string> places = [], vehicles = [];
    public NativePersonPage(NativeAppNavigator app, string? id = null) : base(app, id is null ? "Add person" : "Person details", "Assign locations and vehicles. Days at each location are optional.") { this.id = id; }
    protected override async Task LoadAsync()
    {
        await App.Workspace.LoadAsync(); Body.Clear(); Preview(); var item = App.Workspace.Data.People.FirstOrDefault(p => p.Id == id); if (item is not null) { name.Text = item.Name; age.SelectedItem = item.AgeGroup == "child" ? "Child" : "Adult"; role.SelectedItem = NativeControls.RoleTitle(item.Role); days.Text = item.LocationDays; places.Clear(); places.UnionWith(item.LocationIds); vehicles.Clear(); vehicles.UnionWith(item.VehicleIds); }
        Field("Name or nickname", name); Field("Adult or child", age); Field("Household permissions", role); Section("Locations and vehicles");
        foreach (var place in App.Workspace.Data.Locations) { var target = place.Kind == "vehicle" ? vehicles : places; Body.Add(NativeControls.Check(place.Name, target.Contains(place.Id), value => { if (value) target.Add(place.Id); else target.Remove(place.Id); })); }
        if (App.Workspace.Data.Locations.Length == 0) Link("Add a location first", "/locations/new"); Field("Days at each location (optional)", days); Body.Add(NativeControls.Text("People can belong to multiple households. Each household manages its own access."));
        Body.Add(Button("Save person preview", async () => { if (NativeControls.Clean(name.Text) is not { } title) throw new InvalidOperationException("Enter a name or nickname."); id ??= Guid.NewGuid().ToString("N"); await App.Workspace.SavePersonAsync(new(id, title, age.SelectedIndex == 1 ? "child" : "adult", NativeControls.RoleValue(role), places.ToArray(), vehicles.ToArray(), NativeControls.Clean(days.Text))); await Navigation.PopAsync(); }));
        if (id is not null) { Link("Invitation", "/people/" + id + "/invite"); Link("Critical medications", "/people/" + id + "/medications"); Link("Remove person preview", "/people/" + id + "/remove"); }
    }
}

