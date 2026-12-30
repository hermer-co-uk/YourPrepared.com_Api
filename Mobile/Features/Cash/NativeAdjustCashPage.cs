using PrepperApiModels;
namespace Prepper;

internal sealed class NativeAdjustCashPage : NativeScreen
{
    private CashStashSummary[] stashes = [];
    private Picker? stash;
    private readonly Picker action = NativeControls.Choice("Action", ["Add cash", "Remove cash"], "Add cash");
    private readonly Entry amount = NativeControls.Input("Amount", keyboard: Keyboard.Numeric);
    private (string Id, AdjustCashRequest Request)? pending;
    public NativeAdjustCashPage(NativeAppNavigator app) : base(app, "Add or remove cash", "Update the running balance without exposing a location hint.") { }
    protected override async Task LoadAsync()
    {
        var data = (await App.Cash.LoadAsync()).Overview;
        if (!data.CanManageCash) throw new InvalidOperationException("Cash changes are not permitted for this account, or the API is offline.");
        Body.Clear(); stashes = data.Stashes;
        stash = NativeControls.Choice("Cash stash", stashes.Select((s, i) => $"{i + 1}. {s.Currency} {s.Amount:N2}"));
        Field("Cash stash", stash); Field("Action", action); Field("Amount", amount); Body.Add(Button("Review change", Save));
    }
    private async Task Save()
    {
        if (stash?.SelectedIndex is not >= 0 || !NativeControls.Quantity(amount.Text, out var value) || decimal.Round(value, 2) != value) throw new InvalidOperationException("Choose a stash and enter an amount with up to two decimals.");
        var selected = stashes[stash.SelectedIndex]; var change = action.SelectedIndex == 1 ? -value : value;
        if (!await DisplayAlertAsync("Confirm cash change", $"{action.SelectedItem}: {selected.Currency} {value:N2}?", "Confirm", "Cancel")) return;
        if (pending is not { } previous || previous.Id != selected.Id || previous.Request.Change != change) pending = (selected.Id, new(Guid.NewGuid(), change));
        await App.Cash.AdjustAsync(selected.Id, pending.Value.Request); EnsureCurrent(); pending = null; await Navigation.PopAsync();
    }
}
