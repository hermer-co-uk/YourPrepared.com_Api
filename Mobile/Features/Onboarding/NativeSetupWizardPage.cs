namespace Prepper;

internal sealed class NativeSetupWizardPage : NativeScreen
{
    private static readonly string[] Steps = ["household", "locations", "vehicles", "people", "ai", "downloads"];
    private readonly string step; private Func<Task> save = () => Task.CompletedTask;
    public NativeSetupWizardPage(NativeAppNavigator app, string step) : base(app, "Household setup", $"{(Array.IndexOf(Steps, step) + 1)} of 6 · {step}") { this.step = Steps.Contains(step) ? step : "household"; }
    protected override async Task LoadAsync()
    {
        await App.Workspace.LoadAsync(); Body.Clear(); Preview("Setup tour: these notes stay on this phone. They do not create server households, accounts or permissions.");
        if (step == "household") { var name = NativeControls.Input("Household name", App.Workspace.Data.HouseholdName); Field("Your household", name); save = () => App.Workspace.SetupAsync(name.Text?.Trim() ?? "", App.Workspace.Data.AiChoice); }
        else if (step is "locations" or "vehicles")
        {
            var vehicle = step == "vehicles"; Section(vehicle ? "Vehicles are mobile locations" : "Set up your places first"); foreach (var place in App.Workspace.Data.Locations.Where(p => (p.Kind == "vehicle") == vehicle)) Body.Add(NativeControls.Text(place.Name)); var name = NativeControls.Input(vehicle ? "Vehicle name" : "Location name"); var description = NativeControls.Input("Description"); var type = NativeControls.Choice("Type", vehicle ? ["Car", "Van", "Motorhome", "Boat", "Other"] : ["fixed", "mobile"], vehicle ? "Car" : "fixed"); Field("Name", name); Field("Description", description); Field("Type", type);
            save = async () => { if (NativeControls.Clean(name.Text) is { } title) await App.Workspace.SaveLocationAsync(new(Guid.NewGuid().ToString("N"), title, description.Text ?? "", vehicle ? "vehicle" : (string)type.SelectedItem, vehicle ? type.SelectedItem as string : null)); };
        }
        else if (step == "people")
        {
            Section("Add yourself and the people preparing with you"); foreach (var person in App.Workspace.Data.People) Body.Add(NativeControls.Text(person.Name)); var name = NativeControls.Input("Name or nickname"); var age = NativeControls.Choice("Adult or child", ["Adult", "Child"], "Adult"); var role = NativeControls.Choice("Permissions", ["Full Control", "Read Only", "Stash Consumer"], "Full Control"); var days = NativeControls.Input("Optional days at each place"); var assigned = new HashSet<string>(); Field("Name", name); Field("Adult or child", age); Field("Permissions", role); Section("Locations and vehicles"); foreach (var place in App.Workspace.Data.Locations) Body.Add(NativeControls.Check(place.Name, false, value => { if (value) assigned.Add(place.Id); else assigned.Remove(place.Id); })); Field("Days at locations (optional)", days);
            save = async () => { if (NativeControls.Clean(name.Text) is { } title) await App.Workspace.SavePersonAsync(new(Guid.NewGuid().ToString("N"), title, age.SelectedIndex == 1 ? "child" : "adult", NativeControls.RoleValue(role), assigned.Where(id => App.Workspace.Data.Locations.Any(p => p.Id == id && p.Kind != "vehicle")).ToArray(), assigned.Where(id => App.Workspace.Data.Locations.Any(p => p.Id == id && p.Kind == "vehicle")).ToArray(), days.Text)); };
        }
        else if (step == "ai") { var choice = NativeControls.Choice("AI", ["Use server AI", "Use my own endpoint", "No AI"], App.Workspace.Data.AiChoice == "custom" ? "Use my own endpoint" : App.Workspace.Data.AiChoice == "none" ? "No AI" : "Use server AI"); Field("AI options", choice); Link("Endpoint credentials preview", "/settings/ai/endpoint"); Link("Local AI model", "/downloads/ai"); save = () => App.Workspace.SetupAsync(App.Workspace.Data.HouseholdName, choice.SelectedIndex == 0 ? "server" : choice.SelectedIndex == 1 ? "custom" : "none"); }
        else { Section("Prepare for offline use"); Link("Download choices", "/downloads"); Body.Add(NativeControls.Text("Regional map downloads are available after joining a server. Other packs and local AI are previews.")); }
        Body.Add(Button(step == "downloads" ? "Finish setup preview" : "Save preview and continue", async () => { await save(); await Next(); })); Body.Add(Button("Skip this step", Next, true));
    }
    private Task Next() { var index = Array.IndexOf(Steps, step); return index + 1 < Steps.Length ? App.OpenAsync("/onboarding/" + Steps[index + 1]) : App.HomeAsync(); }
}

