namespace Prepper;

internal sealed class NativeRemoveEquipmentPage : NativeScreen
{
    public NativeRemoveEquipmentPage(NativeAppNavigator app) : base(app, "Remove equipment", "Remove a local equipment preview.") { }
    protected override async Task LoadAsync() { await App.Workspace.LoadAsync(); Body.Clear(); Preview(); foreach (var resource in App.Workspace.Data.Resources.Where(r => r.Kind == "power")) { Body.Add(Button("Remove " + resource.Name, async () => { if (await DisplayAlertAsync("Remove equipment preview?", resource.Name + " will be removed from local previews only.", "Remove", "Cancel")) { await App.Workspace.RemoveResourceAsync(resource.Id); await LoadAsync(); } }, true)); } if (!App.Workspace.Data.Resources.Any(r => r.Kind == "power")) Body.Add(NativeControls.Text("No equipment previews recorded.")); }
}
