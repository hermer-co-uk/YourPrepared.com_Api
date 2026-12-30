using System.Globalization;
using System.Net;
using PrepperApiModels;

namespace Prepper;

internal sealed class ProductStockPage : InventoryPage
{
    private readonly PrepperApiClient _api;
    private readonly Image _front = new() { HeightRequest = 220, Aspect = Aspect.AspectFit, IsVisible = false };
    private readonly Entry _barcode = new() { Placeholder = "Barcode (optional)", Keyboard = Keyboard.Numeric };
    private readonly Entry _name = new() { Placeholder = "Product name" };
    private readonly Entry _brands = new() { Placeholder = "Optional" };
    private readonly Entry _category = new() { Placeholder = "e.g. Fuel" };
    private readonly Entry _package = new() { Placeholder = "e.g. 230 g" };
    private readonly Entry _amount = new() { Placeholder = "Quantity received", Keyboard = Keyboard.Numeric, Text = "1" };
    private readonly Picker _unit = new() { Title = "Unit", ItemsSource = new[] { "each", "g", "kg", "ml", "l" }, SelectedIndex = 0 };
    private readonly Entry _location = new() { Placeholder = "Storage location (optional)" };
    private readonly Entry _bestBefore = new() { Placeholder = "Best before, YYYY-MM-DD (optional)" };
    private readonly Label _description = new() { IsVisible = false };
    private readonly Button _editDetails = new() { IsVisible = false };
    private readonly VerticalStackLayout _draft = new() { Spacing = 8 };
    private Product? _product;
    private ReceiveStockRequest? _pendingReceipt;
    public ProductStockPage(PrepperApiClient api, Product? product, string? barcode, LabelProductDraft? draft,
        FileResult? photo, string? message)
        : base("Product")
    {
        _api = api;
        _barcode.Text = barcode;
        Fields.Add(_front);
        Fields.Add(_description);
        _editDetails.Clicked += (_, _) => SetDraftExpanded(!_draft.IsVisible);
        Fields.Add(_editDetails);
        _draft.Add(Section("Product details"));
        _draft.Add(Action("Read Product Label with AI", IdentifyAsync));
        _draft.Add(_barcode);
        _draft.Add(Action("Look up barcode", FindByBarcodeAsync));
        _draft.Add(new Label { Text = "Product name" });
        _draft.Add(_name);
        _draft.Add(Action("Find saved product by name", FindByNameAsync));
        _draft.Add(new Label { Text = "Brand" });
        _draft.Add(_brands);
        _draft.Add(new Label { Text = "Category" });
        _draft.Add(_category);
        _draft.Add(new Label { Text = "Package size" });
        _draft.Add(_package);
        Fields.Add(_draft);

        Fields.Add(Section("Stock intake"));
        Fields.Add(new Label { Text = "Quantity received" });
        Fields.Add(_amount);
        Fields.Add(_unit);
        Fields.Add(_location);
        Fields.Add(_bestBefore);
        Fields.Add(Action("Add to stock", SaveAsync));

        if (photo is not null)
        {
            ShowLabelPhoto(photo);
        }

        if (product is not null)
        {
            Select(product);
        }
        else if (draft is not null)
        {
            ApplyDraft(draft);
        }
        else if (barcode is not null)
        {
            _editDetails.IsVisible = true;
            SetDraftExpanded(false);
            ShowStatus("Barcode not found. Photograph the label or enter the product details.");
        }

        if (message is not null)
        {
            ShowStatus(message);
        }
    }

    private async Task IdentifyAsync()
    {
        if (await CaptureProductPhotoAsync() is not { } photo)
        {
            return;
        }

        ShowLabelPhoto(photo);
        ShowStatus("Reading the label…");
        var draft = await _api.IdentifyAsync(photo);
        ApplyDraft(draft);

        if (Optional(_barcode.Text) is { } barcode && barcode.All(char.IsAsciiDigit)
            && await _api.LookupAsync(barcode) is { } product)
        {
            Select(product);
            ShowStatus(null);
        }
    }

    private void ApplyDraft(LabelProductDraft draft)
    {
        _name.Text = draft.Name;
        _brands.Text = draft.Brands;
        _category.Text = draft.Category;
        _package.Text = draft.Quantity;
        _barcode.Text = Optional(_barcode.Text) ?? ScannedBarcode.ReadProductCode(draft.Barcode, squareCode: false);
        var needsName = Optional(_name.Text) is null;
        _editDetails.IsVisible = true;
        SetDraftExpanded(needsName);
        ShowStatus(needsName ? "Enter a product name before saving." : null);
    }

    private void ShowLabelPhoto(FileResult photo) =>
        ShowImage(new StreamImageSource { Stream = _ => photo.OpenReadAsync() }, "Captured product label");

    private async Task FindByBarcodeAsync()
    {
        if (Optional(_barcode.Text) is not { } barcode || !barcode.All(char.IsAsciiDigit))
        {
            ShowStatus("Enter the barcode digits.");
            return;
        }

        var product = await _api.LookupAsync(barcode);
        if (product is null)
        {
            ShowStatus("Barcode not found. Photograph the label or enter the product details.");
            return;
        }

        Select(product);
    }

    private async Task FindByNameAsync()
    {
        if (Optional(_name.Text) is not { } name)
        {
            ShowStatus("Enter the beginning of the product name.");
            return;
        }

        var matches = await _api.SearchAsync(name);
        if (matches.Length == 0)
        {
            ShowStatus("No saved product found. You can create one with these details.");
            return;
        }

        var choices = matches.Select((product, index) => $"{index + 1}. {product.Name} · {product.Category}").ToArray();
        var answer = await DisplayActionSheetAsync("Choose a saved product", "Cancel", null, choices);
        var selected = Array.IndexOf(choices, answer);
        if (selected >= 0)
        {
            Select(matches[selected]);
        }
    }

    private void Select(Product product)
    {
        _product = product;
        _draft.IsVisible = false;
        _editDetails.IsVisible = false;
        ShowProductSummary(product.Name, product.Brands, product.Category, product.Quantity, product.Barcode);
        if (Uri.TryCreate(product.FrontImageUrl, UriKind.Absolute, out var front) && front.Scheme == Uri.UriSchemeHttps)
        {
            ShowImage(new UriImageSource { Uri = front, CachingEnabled = true }, $"Front of {product.Name ?? "the product"}");
        }
    }

    private void SetDraftExpanded(bool expanded)
    {
        _draft.IsVisible = expanded;
        _editDetails.Text = expanded ? "Done editing" : "Edit product details";
        ShowProductSummary(_name.Text, _brands.Text, _category.Text, _package.Text, _barcode.Text);
    }

    private void ShowProductSummary(string? name, string? brand, string? category, string? quantity, string? barcode)
    {
        Title = Optional(name) ?? "Product";
        _description.Text = string.Join(" · ", new[] { brand, category, quantity, barcode }
            .Where(field => !string.IsNullOrWhiteSpace(field)));
        _description.IsVisible = _description.Text.Length > 0;
    }

    private void ShowImage(ImageSource source, string description)
    {
        _front.Source = source;
        SemanticProperties.SetDescription(_front, description);
        _front.IsVisible = true;
    }

    private async Task SaveAsync()
    {
        if (!TryQuantity(_amount.Text, out var amount) || _unit.SelectedItem is not string unit
            || unit == "each" && amount != decimal.Truncate(amount))
        {
            ShowStatus("Enter a positive quantity. Counted items need a whole number.");
            return;
        }

        DateOnly? expiry = null;
        if (Optional(_bestBefore.Text) is { } date)
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                ShowStatus("Enter the best-before date as YYYY-MM-DD.");
                return;
            }

            expiry = parsed;
        }

        if (_product is null)
        {
            if (Optional(_name.Text) is not { } name)
            {
                SetDraftExpanded(true);
                ShowStatus("Enter a product name before saving.");
                return;
            }

            var barcode = Optional(_barcode.Text);
            if (barcode is not null && !barcode.All(char.IsAsciiDigit))
            {
                ShowStatus("Enter a barcode containing only digits, or leave it blank.");
                return;
            }

            Product? saved;
            try
            {
                saved = await _api.CreateProductAsync(
                    new CreateProductRequest(barcode, name, Optional(_brands.Text), Optional(_package.Text),
                        Category: Optional(_category.Text)));
            }
            catch (PrepperApiException exception) when (barcode is not null && exception.StatusCode == HttpStatusCode.Conflict)
            {
                saved = await _api.LookupAsync(barcode);
                if (saved is null)
                {
                    throw;
                }
            }

            Select(saved);
        }

        var product = _product!;
        var receipt = new ReceiveStockRequest(_pendingReceipt?.RequestId ?? Guid.Empty,
            product.Id, amount, unit, Optional(_location.Text), expiry);
        if (receipt != _pendingReceipt)
        {
            _pendingReceipt = receipt with { RequestId = Guid.NewGuid() };
        }

        await _api.ReceiveAsync(_pendingReceipt!);
        await Navigation.PopToRootAsync();
        _pendingReceipt = null;
    }
}
