namespace Prepper;

internal sealed class NativeLocationOverviewPage : NativeScreen
{
    private readonly string id;
    public NativeLocationOverviewPage(NativeAppNavigator app, string id) : base(app, "Location overview") { this.id = id; }
    protected override async Task LoadAsync()
    {
        await App.Workspace.LoadAsync(); Body.Clear(); var place = App.Workspace.Data.Locations.FirstOrDefault(p => p.Id == id); var name = place?.Name ?? id; Section(name); if (place is not null) { Preview(); Body.Add(NativeControls.Text(place.Kind + " · " + place.Description)); Link("Edit location preview", "/locations/" + id + "/edit"); }
        foreach (var (title, route) in new[] { ("Add resources", "/add"), ("Consume or remove", "/consume"), ("View stock", "/inventory"), ("Move stock preview", "/locations/move") }) Body.Add(Button(title, () => { App.Session.SelectLocation(name); return App.OpenAsync(route); }, true));
        foreach (var draft in App.Workspace.Data.Resources.Where(r => r.Location == name)) Body.Add(Button($"Preview: {draft.Name} · {draft.Quantity:G29} {draft.Unit}", () => App.OpenAsync("/add/review/" + draft.Id), true));
    }
}
