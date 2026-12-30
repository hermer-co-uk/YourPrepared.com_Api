namespace Prepper;

internal sealed class NativeMapsPage : NativeScreen
{
    public NativeMapsPage(NativeAppNavigator app) : base(app, "Offline maps", "Downloaded regions and map view") { }
    protected override async Task LoadAsync() { Body.Clear(); Body.Add(NativeControls.Notice("Map rendering, location sharing and navigation are not implemented yet.")); var packs = await App.Maps.ListLocalAsync(); foreach (var pack in packs) Body.Add(NativeControls.Card(NativeControls.Text(pack.Name, true), NativeControls.Text($"{pack.SizeBytes / 1024d / 1024:N1} MB saved offline"))); if (packs.Length == 0) Body.Add(NativeControls.Text("No regions downloaded yet.")); Link("Manage regional downloads", "/downloads/maps", false); }
}
