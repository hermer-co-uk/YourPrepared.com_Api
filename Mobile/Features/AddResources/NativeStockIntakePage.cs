using PrepperApiModels;
namespace Prepper;

internal sealed class NativeStockIntakePage : NativeScreen
{
    private Product? product; private readonly CreateProductRequest? create; private readonly string? photo; private readonly Entry quantity = NativeControls.Input("Quantity received", "1", Keyboard.Numeric), location, bestBefore = NativeControls.Input("YYYY-MM-DD (optional)"); private readonly Picker unit = NativeControls.Choice("Unit", ["each", "g", "kg", "ml", "l"], "each"); private ReceiveStockRequest? pending;
    public NativeStockIntakePage(NativeAppNavigator app, Product? product, CreateProductRequest? create, string? photo) : base(app, "Add to stock", product?.Name ?? create?.Name)
    {
        this.product = product; this.create = create; this.photo = photo; location = NativeControls.Input("Storage location", app.Session.Location == "Unspecified location" ? "" : app.Session.Location);
        Field("Quantity received", quantity); Field("Unit", unit); Field("Storage location", location); Field("Best before", bestBefore); Body.Add(Button("Add to stock", Save));
    }
    private async Task Save()
    {
        if (!NativeControls.Quantity(quantity.Text, out var amount) || unit.SelectedItem is not string selected || selected == "each" && decimal.Truncate(amount) != amount) throw new InvalidOperationException("Enter a positive amount. Counted items need whole numbers."); var expiry = NativeControls.Date(bestBefore); var api = App.Session.Api;
        if (product is null) { try { product = await api.CreateProductAsync(create ?? throw new InvalidOperationException("Enter product details first.")); } catch (PrepperApiException e) when (create?.Barcode is not null && e.StatusCode == System.Net.HttpStatusCode.Conflict) { product = await api.LookupAsync(create.Barcode); if (product is null) throw; } }
        EnsureCurrent(); var request = new ReceiveStockRequest(pending?.RequestId ?? Guid.Empty, product.Id, amount, selected, NativeControls.Clean(location.Text), expiry); if (request != pending) pending = request with { RequestId = Guid.NewGuid() }; await api.ReceiveAsync(pending!); EnsureCurrent(); pending = null;
        var note = ""; if (photo is not null) try { await App.Photos.SaveDataUrlAsync(App.Session.ServerAddress, product.Id!, photo); } catch (IOException) { note = " The product photo could not be saved."; }
        await App.Session.LoadLocalAsync(); App.Session.Notify($"Added {amount:G29} {selected} of {product.Name}. {App.Session.Status}{note}"); await App.HomeAsync();
    }
}
