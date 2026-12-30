using PrepperApiModels;

namespace Prepper;

internal sealed class AddProductPage : InventoryPage
{
    private readonly PrepperApiClient _api;

    public AddProductPage(PrepperApiClient api) : base("Add Product")
    {
        _api = api;
        Fields.Add(Action("Scan Bar Code", async () =>
        {
            var scan = await ScanAsync(_api);
            if (scan.Barcode is { } barcode)
            {
                await OpenProductAsync(barcode, requireMatch: scan.FromPhoto);
            }
        }));
        Fields.Add(Action("Read Bar Code with AI", async () =>
        {
            if (await ReadBarcodePhotoAsync(_api) is { } barcode)
            {
                await OpenProductAsync(barcode, requireMatch: true);
            }
        }));
        Fields.Add(Action("Read Product Label with AI", OpenLabelResultAsync));
    }

    private async Task OpenLabelResultAsync()
    {
        var photo = await CaptureProductPhotoAsync();
        if (photo is null)
        {
            await OpenProductAsync();
            return;
        }

        ShowStatus("Reading the label…");
        LabelProductDraft draft;
        try
        {
            draft = await _api.IdentifyAsync(photo);
        }
        catch (PrepperApiException exception)
        {
            await OpenProductAsync(photo: photo, message: exception.Message);
            return;
        }

        await OpenProductAsync(ScannedBarcode.ReadProductCode(draft.Barcode, squareCode: false), draft, photo);
    }

    private async Task OpenProductAsync(string? barcode = null, LabelProductDraft? draft = null,
        FileResult? photo = null, bool requireMatch = false, string? message = null)
    {
        var product = barcode is null ? null : await _api.LookupAsync(barcode);
        if (product is null && requireMatch)
        {
            ShowStatus("No product matched the barcode read from the photo.");
            return;
        }

        ShowStatus(null);
        await Navigation.PushAsync(new ProductStockPage(_api, product, barcode, draft, photo, message));
    }
}
