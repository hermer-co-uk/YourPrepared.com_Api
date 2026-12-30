namespace Prepper;

internal sealed class NativeResourceReviewPage : NativeScreen
{
    private readonly string? id;
    public NativeResourceReviewPage(NativeAppNavigator app, string? id = null) : base(app, "Review resource", "Check what is being recorded before saving.") { this.id = id; }
    protected override async Task LoadAsync()
    {
        await App.Workspace.LoadAsync(); Body.Clear(); Preview("Confirming saves a preview on this phone. Real stock and preparedness totals are unchanged."); var item = id is null ? App.Workspace.Data.Resources.LastOrDefault() : App.Workspace.Data.Resources.FirstOrDefault(r => r.Id == id); if (item is null) { Body.Add(NativeControls.Text("No resource to review. Enter one first.")); Link("Add resources", "/add"); return; }
        Section(item.Name); foreach (var line in new[] { item.Kind + " · " + item.Subtype, $"{item.Quantity:G29} {item.Unit}", "Location: " + item.Location, "Use: " + item.Use, "Person: " + App.Workspace.Data.People.FirstOrDefault(p => p.Id == item.PersonId)?.Name, "Recorded dose: " + item.RecordedDose, "Output (kW): " + item.OutputKw, "Fuel (l/hour): " + item.LitresPerHour, "Generation (kWh/day): " + item.KwhPerDay, "Expiry: " + item.Expiry, "Reminder: " + item.Reminder, "Notes: " + item.Notes }) Body.Add(NativeControls.Text(line)); Body.Add(Button("Save resource preview", async () => { await App.Workspace.SaveResourceAsync(item with { Reviewed = true }); App.Session.Notify("Resource preview saved on this phone. Household stock is unchanged."); await App.HomeAsync(); }));
    }
}
