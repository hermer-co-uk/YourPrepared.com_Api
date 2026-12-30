namespace Prepper;

internal sealed partial class NativeCashPage : NativeScreen
{
    public NativeCashPage(NativeAppNavigator app) : base(app, "Cash", "Physical cash is tracked separately from other stock.") => InitializeComponent();
    protected override async Task LoadAsync()
    {
        var result = await App.Cash.LoadAsync(); EnsureCurrent();
        var data = result.Overview;
        Totals.Clear(); Stashes.Clear();
        foreach (var total in data.Totals) Totals.Add(NativeControls.Text($"{total.Currency} {total.Amount:N2}", true));
        if (data.Totals.Length == 0) Totals.Add(NativeControls.Text("No cash recorded yet."));
        PrivacyNote.Text = result.Offline ? "Saved totals · offline. Previously synced PIN-protected hints can be unlocked on this phone. Cash balance changes require a connection." : data.CanViewLocations ? "Location hints are hidden until opened. Protected hints also require the PIN, shared in person only." : "Totals only. Cash locations and hints are hidden unless the household owner grants you access.";
        AddCash.IsVisible = AdjustCash.IsVisible = data.CanManageCash;
        Access.IsVisible = data.CanManageAccess;
        foreach (var stash in data.Stashes)
        {
            Stashes.Add(NativeControls.Card(NativeControls.Text($"{stash.Currency} {stash.Amount:N2}", true),
                Button(stash.PinProtected ? "Unlock location hint" : "View location hint", () => App.OpenAsync("/cash/location/" + Uri.EscapeDataString(stash.Id)), true)));
        }
    }
    private async void Refresh_Clicked(object? sender, EventArgs args) => await Run(LoadAsync);
    private async void Add_Clicked(object? sender, EventArgs args) => await Run(() => App.OpenAsync("/cash/add"));
    private async void Adjust_Clicked(object? sender, EventArgs args) => await Run(() => App.OpenAsync("/cash/adjust"));
    private async void Access_Clicked(object? sender, EventArgs args) => await Run(() => App.OpenAsync("/cash/access"));
}


