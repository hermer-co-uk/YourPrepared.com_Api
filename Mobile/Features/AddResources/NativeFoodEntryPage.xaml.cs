using PrepperApiModels;
namespace Prepper;

internal sealed partial class NativeFoodEntryPage : NativeScreen
{
    public NativeFoodEntryPage(NativeAppNavigator app) : base(app, "Add food", "Choose how to identify the product.") => InitializeComponent();

    private async void Scan_Clicked(object? sender, EventArgs args) => await Run(async () =>
    {
        var scan = await App.Device.ScanAsync(App.Session.Api);
        if (scan.Barcode is { } code) await Lookup(code, scan.FromPhoto);
    });

    private async void BarcodePhoto_Clicked(object? sender, EventArgs args) => await Run(async () =>
    {
        if (await App.Device.PhotographAsync() is not { } photo) return;
        var read = await App.Session.Api.IdentifyBarcodeAsync(photo);
        if (read.Barcode is { } code) await Lookup(code, true);
        else Status("No barcode could be read. Try another photo.");
    });

    private async void Label_Clicked(object? sender, EventArgs args) => await Run(ReadLabel);
    private async void Manual_Clicked(object? sender, EventArgs args) => await Run(() => App.OpenAsync("/add/manual"));

    private async Task Lookup(string barcode, bool requireMatch)
    {
        var product = await App.Session.Api.LookupAsync(barcode);
        EnsureCurrent();
        if (product is null && requireMatch) { Status("No product matched the barcode read from the photo."); return; }
        await Navigation.PushAsync(new NativeProductPage(App, product, barcode: barcode));
    }

    private async Task ReadLabel()
    {
        if (await App.Device.PhotographAsync() is not { } photo) return;
        var image = await DeviceCaptureService.PhotoDataUrlAsync(photo);
        LabelProductDraft? draft = null;
        string? message = null;
        try { draft = await App.Session.Api.IdentifyAsync(photo); }
        catch (PrepperApiException e) { message = e.Message; }
        var code = ScannedBarcode.ReadProductCode(draft?.Barcode, false);
        var product = code is null ? null : await App.Session.Api.LookupAsync(code);
        EnsureCurrent();
        await Navigation.PushAsync(new NativeProductPage(App, product, draft, code, image, message));
    }
}
