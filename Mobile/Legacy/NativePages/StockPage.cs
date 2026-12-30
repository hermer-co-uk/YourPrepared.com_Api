using PrepperApiModels;

namespace Prepper;

internal sealed class StockPage : InventoryPage
{
    private readonly PrepperApiClient _api;
    private readonly bool _remove;
    private readonly Entry _barcode = new() { Placeholder = "Barcode", Keyboard = Keyboard.Numeric };
    private readonly Picker _category = new() { Title = "Category" };
    private readonly Picker _product = new() { Title = "Product" };
    private readonly VerticalStackLayout _items = new() { Spacing = 10 };
    private StockLot[] _stock = [];
    private ProductChoice[] _products = [];
    private readonly Label _syncStatus = new() { FontSize = 13 };
    private IDispatcherTimer? _refreshTimer;
    private bool _refreshing;
    private bool _refreshingPickers;
    private string? _scannedProductId;
    private (string LotId, RemoveStockRequest Request)? _pendingRemoval;

    public StockPage(PrepperApiClient api, bool remove) : base(remove ? "Remove Product" : "View Stock")
    {
        _api = api;
        _remove = remove;
        Fields.Add(_syncStatus);

        if (remove)
        {
            Fields.Add(Action("Scan barcode", async () =>
            {
                var scan = await ScanAsync(_api);
                if (scan.Barcode is { } barcode)
                {
                    _barcode.Text = barcode;
                    await FindScannedAsync();
                }
            }));
            Fields.Add(Action("Read barcode from photo (AI)", async () =>
            {
                if (await ReadBarcodePhotoAsync(_api) is { } barcode)
                {
                    _barcode.Text = barcode;
                    await FindScannedAsync();
                }
            }));
            Fields.Add(_barcode);
            Fields.Add(Action("Look up barcode", FindScannedAsync));
        }

        Fields.Add(Action("Browse all stock", async () =>
        {
            _scannedProductId = null;
            await LoadAsync();
        }));
        Fields.Add(Section("Browse by category"));
        Fields.Add(_category);
        Fields.Add(_product);
        Fields.Add(_items);

        _category.SelectedIndexChanged += (_, _) =>
        {
            if (!_refreshingPickers)
            {
                SetProducts();
            }
        };
        _product.SelectedIndexChanged += (_, _) =>
        {
            if (!_refreshingPickers)
            {
                ShowLots();
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _refreshTimer ??= Dispatcher.CreateTimer();
        _refreshTimer.Interval = TimeSpan.FromSeconds(30);
        _refreshTimer.Tick -= OnRefreshTick;
        _refreshTimer.Tick += OnRefreshTick;
        _refreshTimer.Start();
        Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        await RunAsync(LoadAsync);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _refreshTimer?.Stop();
        Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
    }

    private async void OnRefreshTick(object? sender, EventArgs args) => await RunAsync(LoadAsync);
    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs args) =>
        Dispatcher.Dispatch(async () => await RunAsync(LoadAsync));

    private async Task FindScannedAsync()
    {
        var barcode = Optional(_barcode.Text);
        if (barcode is null || !barcode.All(char.IsAsciiDigit))
        {
            ShowStatus("Scan a barcode or enter its digits.");
            return;
        }

        var product = await _api.LookupAsync(barcode);
        _scannedProductId = product?.Id;
        if (_scannedProductId is null)
        {
            ShowStatus("That barcode was not found. Browse stock by category to find the item.");
            return;
        }

        await LoadAsync();
        ShowStatus(null);
    }

    private async Task LoadAsync()
    {
        if (_refreshing)
        {
            return;
        }
        _refreshing = true;
        try
        {
            var category = _category.SelectedItem as string;
            var productId = _product.SelectedIndex > 0 ? _products[_product.SelectedIndex - 1].Id : null;
            _stock = await _api.ListAsync(_scannedProductId);
            _syncStatus.Text = _api.Status;
            _refreshingPickers = true;
            try
            {
                var categories = _stock.Select(CategoryOf).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(value => value, StringComparer.OrdinalIgnoreCase).ToList();
                categories.Insert(0, "All categories");
                _category.ItemsSource = categories;
                _category.SelectedIndex = Math.Max(0, categories.FindIndex(value =>
                    string.Equals(value, category, StringComparison.OrdinalIgnoreCase)));
            }
            finally
            {
                _refreshingPickers = false;
            }

            SetProducts(productId);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private IEnumerable<StockLot> InSelectedCategory()
    {
        var category = _category.SelectedItem as string;
        return _category.SelectedIndex <= 0 ? _stock :
            _stock.Where(lot => string.Equals(CategoryOf(lot), category, StringComparison.OrdinalIgnoreCase));
    }

    private void SetProducts(string? selectedProductId = null)
    {
        _products = InSelectedCategory().GroupBy(lot => lot.ProductId)
            .Select(lots => new ProductChoice(lots.Key, lots.First().ProductName ?? lots.Key))
            .OrderBy(product => product.Name, StringComparer.OrdinalIgnoreCase).ToArray();

        _refreshingPickers = true;
        try
        {
            _product.ItemsSource = new[] { "All products" }.Concat(_products.Select(product => product.Name)).ToArray();
            _product.SelectedIndex = Array.FindIndex(_products, product => product.Id == selectedProductId) + 1;
        }
        finally
        {
            _refreshingPickers = false;
        }

        ShowLots();
    }

    private void ShowLots()
    {
        _items.Clear();
        var matching = InSelectedCategory();
        if (_product.SelectedIndex > 0)
        {
            var selected = _products[_product.SelectedIndex - 1].Id;
            matching = matching.Where(lot => lot.ProductId == selected);
        }

        var lots = matching.ToArray();
        if (lots.Length == 0)
        {
            _items.Add(new Label { Text = "No stock in this selection." });
            return;
        }

        var products = lots.GroupBy(lot => lot.ProductId)
            .OrderBy(group => group.First().ProductName ?? group.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var product in products)
        {
            var firstLot = product.First();
            var totals = product.GroupBy(lot => lot.Unit)
                .Select(group => $"{group.Sum(lot => lot.AvailableQuantity)} {group.Key}");
            var entry = new VerticalStackLayout { Spacing = 8, Padding = new Thickness(0, 6) };
            entry.Add(Section(firstLot.ProductName ?? product.Key));
            entry.Add(new Label { Text = $"In stock: {string.Join(" · ", totals)}" });

            foreach (var lot in product)
            {
                var details = string.Join(" · ", new[]
                {
                    $"{lot.AvailableQuantity} {lot.Unit}",
                    lot.Location,
                    lot.BestBefore is { } date ? $"Best before {date:d}" : null
                }.Where(value => value is not null));
                if (_remove || lot.Location is not null || lot.BestBefore is not null)
                {
                    entry.Add(new Label { Text = details });
                }

                if (_remove)
                {
                    entry.Add(Action("Remove from this lot", () => RemoveAsync(lot)));
                }
            }

            _items.Add(entry);
        }
    }

    private async Task RemoveAsync(StockLot lot)
    {
        var text = await DisplayPromptAsync("Remove stock",
            $"How much of {lot.ProductName ?? "this item"}? Available: {lot.AvailableQuantity} {lot.Unit}.",
            accept: "Remove", cancel: "Cancel", keyboard: Keyboard.Numeric);
        if (text is null)
        {
            return;
        }

        if (!TryQuantity(text, out var quantity) || quantity > lot.AvailableQuantity
            || lot.Unit == "each" && quantity != decimal.Truncate(quantity))
        {
            ShowStatus("Enter a valid amount no greater than the stock available in this lot.");
            return;
        }

        if (_pendingRemoval is not { } pending || pending.LotId != lot.Id || pending.Request.Quantity != quantity)
        {
            _pendingRemoval = (lot.Id, new RemoveStockRequest(Guid.NewGuid(), quantity));
        }

        var updated = await _api.RemoveAsync(lot.Id, _pendingRemoval.Value.Request);
        _syncStatus.Text = _api.Status;
        _pendingRemoval = null;
        updated = updated with { Category = updated.Category ?? lot.Category };
        _stock = _stock.Select(current => current.Id == lot.Id ? updated : current)
            .Where(current => current.AvailableQuantity > 0).ToArray();
        SetProducts();
        ShowStatus($"Removed {quantity} {lot.Unit}.");
    }

    private static string CategoryOf(StockLot lot) => lot.Category ?? "Uncategorised";

    private sealed record ProductChoice(string Id, string Name);
}
