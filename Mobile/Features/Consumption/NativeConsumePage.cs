using PrepperApiModels;
namespace Prepper;

internal sealed class NativeConsumePage : NativeScreen
{
    private readonly string productId; private Picker? batch; private StockLot[] lots = []; private readonly Entry quantity = NativeControls.Input("Quantity", "1", Keyboard.Numeric); private (string Lot, RemoveStockRequest Request)? pending;
    public NativeConsumePage(NativeAppNavigator app, string productId) : base(app, "Consume stock", "Choose the batch and amount to take from this location.") { this.productId = productId; }
    protected override async Task LoadAsync()
    {
        await App.Session.LoadLocalAsync(); Body.Clear(); lots = App.Session.Stock.Where(v => v.ProductId == productId).OrderBy(v => v.BestBefore ?? DateOnly.MaxValue).ToArray(); if (lots.Length == 0) { Body.Add(NativeControls.Text("No stock is available here.")); return; }
        Section(lots[0].ProductName ?? "Product"); batch = NativeControls.Choice("Source batch", lots.Select(v => $"{v.Location ?? "Unspecified location"} · {v.AvailableQuantity:G29} {v.Unit} · {v.BestBefore?.ToString("d MMM yyyy") ?? "No expiry"}")); batch.SelectedIndex = 0; Field("Source batch", batch); Field("Quantity to consume", quantity); Body.Add(Button("Review consumption", Save));
    }
    private async Task Save()
    {
        if (batch?.SelectedIndex is not >= 0 || !NativeControls.Quantity(quantity.Text, out var amount)) throw new InvalidOperationException("Choose a batch and enter a positive quantity."); var lot = lots[batch.SelectedIndex]; if (amount > lot.AvailableQuantity || lot.Unit == "each" && decimal.Truncate(amount) != amount) throw new InvalidOperationException("Enter an available quantity. Counted items need whole numbers.");
        if (!await DisplayAlertAsync("Consume stock?", $"Remove {amount:G29} {lot.Unit} of {lot.ProductName} from {lot.Location ?? "Unspecified location"}?", "Consume", "Cancel")) return;
        if (pending is not { } old || old.Lot != lot.Id || old.Request.Quantity != amount) pending = (lot.Id, new(Guid.NewGuid(), amount)); await App.Session.Api.RemoveAsync(lot.Id, pending.Value.Request); EnsureCurrent(); pending = null; await App.Session.LoadLocalAsync(); App.Session.Notify("Consumption saved. " + App.Session.Status); await App.HomeAsync();
    }
}
