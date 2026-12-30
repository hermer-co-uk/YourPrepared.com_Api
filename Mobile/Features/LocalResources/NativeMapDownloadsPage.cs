namespace Prepper;

internal sealed class NativeMapDownloadsPage : NativeScreen
{
    private readonly bool setup;
    private CancellationTokenSource stop = new();
    private readonly VerticalStackLayout regions = new() { Spacing = 12 };
    public NativeMapDownloadsPage(NativeAppNavigator app, bool setup = false) : base(app, "Offline map downloads", "Download a regional PMTiles archive from your server. Map display and navigation will follow.")
    { this.setup = setup; }
    protected override async Task LoadAsync()
    {
        if (stop.IsCancellationRequested) { stop.Dispose(); stop = new(); }
        Body.Clear();
#if DEBUG
        Body.Add(NativeControls.Text("Development location: Devon (simulated GPS)."));
#endif
        foreach (var local in await App.Maps.ListLocalAsync()) Body.Add(NativeControls.Text("Saved offline: " + local.Name));
        Body.Add(Button("Refresh available regions", Refresh, true));
        if (setup) Body.Add(Button("Continue / skip maps", async () => { await App.Connection.CompleteMapsAsync(); await App.HomeAsync(); }, true));
        Body.Add(regions);
        await Refresh();
    }
    private async Task Refresh()
    {
        var packs = await App.Maps.ListAsync(stop.Token);
        regions.Clear();
        foreach (var pack in packs)
        {
            var progress = new Label { Text = App.Maps.IsDownloaded(pack) ? "Downloaded and verified" : $"{pack.SizeBytes / 1024d / 1024:N1} MB" };
            var download = Button("Download " + pack.Name, async () => { await App.Maps.DownloadAsync(pack, new Progress<(long Received, long Total)>(value => progress.Text = $"{100d * value.Received / value.Total:N0}% downloaded"), stop.Token); progress.Text = "Downloaded and verified"; });
            download.IsEnabled = !App.Maps.IsDownloaded(pack);
            regions.Add(NativeControls.Card(NativeControls.Text(pack.Name, true), progress, download));
        }
        if (packs.Length == 0) Status("No regions are configured on this server.");
    }
    protected override void OnDisappearing() { stop.Cancel(); base.OnDisappearing(); }
}


