namespace Prepper;

internal sealed class NativeSettingsPage : NativeScreen
{
    public NativeSettingsPage(NativeAppNavigator app) : base(app, "Settings", "Connections, barcode scanning and offline resources")
    {
        Body.Add(NativeControls.Card(NativeControls.Text(app.Connection.Active?.HouseholdName ?? "Household", true), NativeControls.Text(app.Connection.Active?.Server ?? "Not connected")));
        var scanner = NativeControls.Choice("Barcode scanner", ["Google ML Kit", "ZXing"], ScannerSettings.Provider == ScannerProvider.Google ? "Google ML Kit" : "ZXing"); scanner.SelectedIndexChanged += (_, _) => ScannerSettings.Provider = scanner.SelectedIndex == 0 ? ScannerProvider.Google : ScannerProvider.ZXing; Field("Barcode scanner", scanner);
        Link("Connected households", "/households"); Link("Setup wizard preview", "/onboarding/household"); Link("AI options", "/settings/ai"); Link("Offline downloads", "/downloads"); Body.Add(Button("Sync details", () => App.Device.OpenSyncAsync(App.Session.Api), true)); Link("Screen guide", "/screens");
        Body.Add(Button("Reset this app", async () => { if (!await DisplayAlertAsync("Reset this app?", "This removes saved sign-ins, downloaded stock, local photos, preferences, previews and unsynced changes from this phone. Server data is kept. You will need a new invitation to join again.", "Reset app", "Cancel")) return; await App.Reset.ResetAsync(); await App.HomeAsync(); }, true));
    }
}
