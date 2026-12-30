using PrepperApiModels;
namespace Prepper;

internal sealed class NativeProductPage : NativeScreen
{
    private string? initialMessage; private Product? product; private Nutrition? draftNutrition; private readonly Entry name, brand, category, package, barcode; private string? photo;
    private readonly Image image = new() { HeightRequest = 230, Aspect = Aspect.AspectFit };
    public NativeProductPage(NativeAppNavigator app, Product? product = null, LabelProductDraft? draft = null, string? barcode = null, string? photo = null, string? message = null) : base(app, product?.Name ?? "Review product", "Check the product before adding or consuming stock.")
    {
        this.product = product; this.photo = photo; name = NativeControls.Input("Product name", draft?.Name); brand = NativeControls.Input("Brand", draft?.Brands); category = NativeControls.Input("Category", draft?.Category ?? "Food"); package = NativeControls.Input("e.g. 400 g", draft?.Quantity); this.barcode = NativeControls.Input("Barcode (optional)", barcode ?? draft?.Barcode, Keyboard.Numeric);
        initialMessage = message;
    }
    protected override async Task LoadAsync() { if (product is not null) product = App.Session.Data.Products.FirstOrDefault(p => p.Id == product.Id) ?? product; await Render(); if (initialMessage is not null) { Status(initialMessage); initialMessage = null; } }
    private async Task Render()
    {
        Body.Clear();
        var picture = photo; if (picture is null && product?.Id is { } id) picture = await App.Photos.ReadAsync(App.Session.ServerAddress, id);
        if (picture is not null) { image.Source = FromData(picture); Body.Add(image); } else if (product?.FrontImageUrl is { } url && Connectivity.Current.NetworkAccess == NetworkAccess.Internet && Uri.TryCreate(url, UriKind.Absolute, out var remote) && remote.Scheme == "https") { image.Source = new UriImageSource { Uri = remote, CachingEnabled = true }; Body.Add(image); } else Body.Add(NativeControls.Text("No product photo saved on this phone."));
        Body.Add(Button("Take product photo", async () => { if (await App.Device.PhotographAsync() is not { } file) return; photo = await DeviceCaptureService.PhotoDataUrlAsync(file); EnsureCurrent(); if (product?.Id is { } key && photo is not null) await App.Photos.SaveDataUrlAsync(App.Session.ServerAddress, key, photo); await Render(); }, true));
        if (product is null) { Field("Product name", name); Field("Barcode (optional)", barcode); Field("Brand", brand); Field("Category", category); Field("Package size", package); Body.Add(Button("Find saved product by name", FindSaved, true)); }
        else { Section(product.Name ?? "Product"); Body.Add(NativeControls.Text(string.Join(" · ", new[] { product.Brands, product.Category, product.Quantity, product.Barcode }.Where(v => !string.IsNullOrWhiteSpace(v))))); }
        var nutrition = (product?.Nutrition ?? draftNutrition) is { } facts ? NutritionServing.Enrich(facts, product?.Quantity ?? package.Text) : null;
        Body.Add(NativeControls.Card(NativeControls.Text("Nutrition", true), NativeControls.Text(nutrition?.CaloriesPerServing is { } kcal ? $"{kcal:G4} kcal per serving" : "Calories: Not recorded"), NativeControls.Text(nutrition?.ServingsPerItem is { } servings ? $"{servings:G4} servings per item" : "Servings per item: Not recorded")));
        if (nutrition?.CaloriesPerServing is null) Body.Add(Button("Scan with AI", () => Navigation.PushAsync(new NativeNutritionPage(App, product, product?.Quantity ?? package.Text, async value => { draftNutrition = value; if (product is not null) product = App.Session.Data.Products.FirstOrDefault(p => p.Id == product.Id) ?? product; await Task.CompletedTask; })), true));
        if (nutrition is not null) { Body.Add(NativeControls.Text($"Per {nutrition.Basis}: protein {Show(nutrition.ProteinGrams)} g · carbohydrate {Show(nutrition.CarbohydrateGrams)} g · sugars {Show(nutrition.SugarsGrams)} g · fat {Show(nutrition.FatGrams)} g · fibre {Show(nutrition.FiberGrams)} g · salt {Show(nutrition.SaltGrams)} g")); }
        Body.Add(Button(product is null ? "Continue to stock details" : "Add to stock", Intake));
        if (product is not null) { var lots = App.Session.Stock.Where(l => l.ProductId == product.Id).ToArray(); if (lots.Length > 0) { Link("Consume from stock", "/consume/" + Uri.EscapeDataString(product.Id!)); foreach (var lot in lots) Body.Add(NativeControls.Card(NativeControls.Text($"{lot.AvailableQuantity:G29} {lot.Unit} · {lot.Location ?? "Unspecified location"}", true), NativeControls.Text("Best before: " + (lot.BestBefore?.ToString("d MMM yyyy") ?? "Not recorded")))); } Link("Move stock preview", "/locations/move/" + Uri.EscapeDataString(product.Id!)); }
        ShowHistory();
    }
    private void ShowHistory()
    {
        if (product is null) return;
        var lots = App.Session.Data.Lots.Where(lot => lot.ProductId == product.Id).ToArray();
        var entries = lots.Select(lot => (At: lot.ReceivedAtUtc, Text: $"Added {lot.Quantity:G29} {lot.Unit} · {lot.Location ?? "Unspecified location"}"))
            .Concat(App.Session.Data.Removals.Where(entry => lots.Any(lot => lot.Id == entry.LotId)).Select(entry =>
            {
                var lot = lots.First(value => value.Id == entry.LotId);
                return (At: entry.RemovedAtUtc, Text: $"Consumed {entry.Quantity:G29} {lot.Unit} · {lot.Location ?? "Unspecified location"}");
            })).OrderByDescending(value => value.At).Take(12).ToArray();
        if (entries.Length == 0) return;
        Section("Stock history");
        foreach (var entry in entries) Body.Add(NativeControls.Text($"{entry.At.ToLocalTime():d MMM yyyy} · {entry.Text}"));
    }
    private static string Show(double? value) => value?.ToString("G4") ?? "?";
    private static ImageSource FromData(string value) { var comma = value.IndexOf(','); var bytes = Convert.FromBase64String(value[(comma + 1)..]); return ImageSource.FromStream(() => new MemoryStream(bytes)); }
    private async Task FindSaved() { if (NativeControls.Clean(name.Text) is not { } query) throw new InvalidOperationException("Enter a product name to search."); var matches = await App.Session.Api.SearchAsync(query); EnsureCurrent(); if (matches.Length == 0) { Status("No saved product found. You can create one with these details."); return; } var labels = matches.Select((p, i) => $"{i + 1}. {p.Name} · {p.Category}").ToArray(); var answer = await DisplayActionSheetAsync("Saved products", "Cancel", null, labels); var index = Array.IndexOf(labels, answer); if (index >= 0) { product = matches[index]; await Render(); } }
    private Task Intake() { CreateProductRequest? request = null; if (product is null) { if (NativeControls.Clean(name.Text) is not { } title) throw new InvalidOperationException("Enter a product name."); var code = NativeControls.Clean(barcode.Text); if (code is not null && !code.All(char.IsAsciiDigit)) throw new InvalidOperationException("Use digits for the barcode or leave it blank."); request = new(code, title, NativeControls.Clean(brand.Text), NativeControls.Clean(package.Text), Nutrition: draftNutrition is null ? null : NutritionServing.Enrich(draftNutrition, package.Text), Category: NativeControls.Clean(category.Text)); } return Navigation.PushAsync(new NativeStockIntakePage(App, product, request, photo)); }
}





