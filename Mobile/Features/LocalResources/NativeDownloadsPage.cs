namespace Prepper;

internal sealed class NativeDownloadsPage : NativeScreen
{
    public NativeDownloadsPage(NativeAppNavigator app, bool setup = false) : base(app, "Download local resources", "Choose what to keep offline. You can revisit downloads from Settings.")
    {
        if (!setup) Link("Offline regional maps", "/downloads/maps"); Link("Local AI · recommended", "/downloads/ai"); Link("Reference resource packs", "/downloads/packs");
        Body.Add(Button("Continue", async () => { if (setup) { await App.Session.RefreshAsync(); if (App.Session.Data.StashId.Length == 0) throw new InvalidOperationException("Your stock has not downloaded yet. Check the connection and try again."); await App.Connection.CompleteResourcesAsync(); } await App.HomeAsync(); }));
        Body.Add(NativeControls.Text("Local AI and reference packs are previews. Household stock is synced independently."));
    }
}
