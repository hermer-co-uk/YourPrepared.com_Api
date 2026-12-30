using PrepperApiModels;
namespace Prepper;

internal sealed class NativeResourceEntryPage : NativeScreen
{
    private bool built; private readonly string kind; private Picker? subtype, unit, location, person; private readonly Entry name = NativeControls.Input("Item name"), quantity = NativeControls.Input("Quantity", "1", Keyboard.Numeric), use = NativeControls.Input("e.g. Generator, vehicle, cooking or heating"), dose = NativeControls.Input("Existing prescribed dose / daily use"), expiry = NativeControls.Input("YYYY-MM-DD (optional)"), reminder = NativeControls.Input("YYYY-MM-DD (optional)"), output = NativeControls.Input("Rated output (kW)", keyboard: Keyboard.Numeric), rate = NativeControls.Input("Litres per hour", keyboard: Keyboard.Numeric), daily = NativeControls.Input("Average kWh/day", keyboard: Keyboard.Numeric), notes = NativeControls.Input("Notes or linked equipment");
    public NativeResourceEntryPage(NativeAppNavigator app, string kind) : base(app, kind switch { "water" => "Add water", "fuel" => "Add fuel", "medicine" => "General medicines", "critical-medicine" => "Critical medicines", "power" => "Add power equipment", _ => "Add supplies" }, "Record the quantity, location and rotation details.") { this.kind = kind; }
    protected override async Task LoadAsync()
    {
        await App.Workspace.LoadAsync(); if (built) { if (location is not null) { var current = location.SelectedItem as string; location.ItemsSource = App.Session.Locations.ToList(); location.SelectedItem = current ?? App.Session.Locations.LastOrDefault(); } if (person is not null) { var current = person.SelectedItem; person.ItemsSource = App.Workspace.Data.People.Select(p => p.Name).ToList(); person.SelectedItem = current; } return; }
        built = true; Body.Clear(); Preview();
        var types = kind switch { "water" => new[] { "Drinking", "Non-drinking" }, "fuel" => ["Petrol", "Diesel", "LPG", "Heating oil", "Stove gas", "Heating gas", "Logs"], "power" => ["Home battery", "Generator", "Solar"], _ => ["General"] }; subtype = NativeControls.Choice("Type", types, types[0]); Field("Type", subtype); Field("Name", name); Field(kind == "power" ? "Quantity / battery capacity" : "Quantity", quantity);
        unit = NativeControls.Choice("Unit", ["each", "l", "ml", "g", "kg", "bags", "tablets", "capsules", "units", "kWh"], kind is "water" or "fuel" ? "l" : kind == "power" ? "kWh" : "each"); SetUnits(); subtype.SelectedIndexChanged += (_, _) => SetUnits(); Field("Unit", unit);
        location = NativeControls.Choice("Storage location", App.Session.Locations, App.Session.Location); Field("Storage location", location); Link("Add a location preview", "/locations/new");
        if (kind == "fuel") { Field("Intended use", use); Body.Add(NativeControls.Text("Fuel here is stored outside the vehicle's tank. Record its linked generator or vehicle in Notes.")); }
        if (kind == "critical-medicine") { person = NativeControls.Choice("Person", App.Workspace.Data.People.Select(p => p.Name)); Field("Person", person); Field("Recorded dose / daily use", dose); Link("Add person preview", "/people/new"); }
        if (kind == "power") { Field("Generator rated output (kW)", output); Field("Generator fuel consumption (l/hour)", rate); Field("Solar average generation (kWh/day)", daily); Field("Fuel type / equipment use", use); }
        Field("Expiry / best before", expiry); Field("Rotation reminder", reminder); Field("Notes / linked equipment", notes); Body.Add(Button("Review resource preview", Review));
    }
    private void SetUnits() { if (unit is null) return; var selected = subtype?.SelectedItem as string ?? ""; string[] options = kind switch { "water" => ["l", "ml"], "fuel" => selected.Contains("gas", StringComparison.OrdinalIgnoreCase) || selected == "LPG" ? ["g", "kg"] : selected == "Logs" ? ["kg", "bags"] : ["l", "ml"], "power" => selected == "Home battery" ? ["kWh"] : ["each"], "medicine" or "critical-medicine" => ["each", "tablets", "capsules", "ml", "units", "g"], _ => ["each", "g", "kg", "ml", "l"] }; unit.ItemsSource = options; unit.SelectedIndex = 0; }
    private async Task Review()
    {
        if (NativeControls.Clean(name.Text) is not { } title || !NativeControls.Quantity(quantity.Text, out var amount) || location?.SelectedItem is not string place || unit?.SelectedItem is not string selected) throw new InvalidOperationException("Enter an item name, positive quantity, unit and storage location."); string? personId = null; if (kind == "critical-medicine") { if (person?.SelectedIndex is not >= 0 || NativeControls.Clean(dose.Text) is null) throw new InvalidOperationException("Choose a person and enter their recorded dose."); personId = App.Workspace.Data.People[person.SelectedIndex].Id; }
        var id = Guid.NewGuid().ToString("N"); await App.Workspace.SaveResourceAsync(new(id, kind, title, amount, selected, place, subtype?.SelectedItem as string, NativeControls.Clean(use.Text), personId, NativeControls.Clean(dose.Text), NativeControls.Date(expiry), NativeControls.Date(reminder), Number(output), Number(rate), Number(daily), NativeControls.Clean(notes.Text))); await App.OpenAsync("/add/review/" + id);
    }
    private static decimal? Number(Entry input) { if (string.IsNullOrWhiteSpace(input.Text)) return null; if (!decimal.TryParse(input.Text, out var value) || value < 0) throw new InvalidOperationException("Equipment values must be valid non-negative numbers."); return value; }
}

