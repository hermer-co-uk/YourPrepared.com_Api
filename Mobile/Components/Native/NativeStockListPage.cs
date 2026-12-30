namespace Prepper;

internal abstract class NativeStockListPage : NativeScreen
{
    private StockFiltersView? filters; private readonly VerticalStackLayout items = new() { Spacing = 12 }; private readonly bool consume;
    protected NativeStockListPage(NativeAppNavigator app, bool consume) : base(app, consume ? "Consume or remove" : "View stock", "Search your stock or browse by category and location.") { this.consume = consume; }
    private void Changed() => Dispatcher.Dispatch(Render);
    protected override void OnAppearing() { App.Session.Changed -= Changed; App.Session.Changed += Changed; base.OnAppearing(); }
    protected override void OnDisappearing() { App.Session.Changed -= Changed; base.OnDisappearing(); }
    protected override async Task LoadAsync() { await App.Workspace.LoadAsync(); await App.Session.LoadLocalAsync(); Build(); await App.Session.RefreshAsync(); EnsureCurrent(); Build(); }
    private void Build()
    {
        Body.Clear(); if (consume) { Body.Add(Button("Scan barcode", async () => { var scan = await App.Device.ScanAsync(App.Session.Api); if (scan.Barcode is not { } code) return; var product = await App.Session.Api.LookupAsync(code); EnsureCurrent(); if (product is null || !App.Session.Stock.Any(l => l.ProductId == product.Id)) { Status("This product is not in stock at the selected location."); return; } await App.OpenAsync("/consume/" + Uri.EscapeDataString(product.Id!)); })); }
        filters = new StockFiltersView(App.Session); filters.Changed += Render; Body.Add(filters); Body.Add(items); if (consume) Link("Remove equipment preview", "/consume/equipment"); Render();
    }
    private void Render()
    {
        if (filters is null) return; items.Clear(); var lots = App.Session.Stock.Where(v => (v.ProductName ?? "").Contains(filters.Search, StringComparison.OrdinalIgnoreCase) && (filters.Category is null || (v.Category ?? "Uncategorised") == filters.Category));
        foreach (var group in lots.GroupBy(v => v.ProductId).OrderBy(g => g.First().ProductName)) { var name = group.First().ProductName ?? group.Key; var total = string.Join(" · ", group.GroupBy(v => v.Unit).Select(g => $"{g.Sum(v => v.AvailableQuantity):G29} {g.Key}")); items.Add(NativeControls.Card(NativeControls.Text(name, true), NativeControls.Text(total), Button(consume ? "Choose batch" : "View product", () => App.OpenAsync((consume ? "/consume/" : "/product/") + Uri.EscapeDataString(group.Key)), true))); }
        if (items.Children.Count == 0) items.Add(NativeControls.Text("No matching stock. Change the category, search or location."));
    }
}

