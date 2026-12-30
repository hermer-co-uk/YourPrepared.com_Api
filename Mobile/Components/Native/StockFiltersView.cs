namespace Prepper;

internal sealed class StockFiltersView : ContentView
{
    private readonly Entry search = NativeControls.Input("Search stock"); private readonly Picker location, category;
    public string Search => search.Text ?? ""; public string? Category => category.SelectedIndex > 0 ? category.SelectedItem as string : null; public string Location => location.SelectedIndex > 0 ? location.SelectedItem as string ?? "" : "";
    public event Action? Changed;
    public StockFiltersView(StashUiSession session)
    {
        location = NativeControls.Choice("Location", new[] { "All locations" }.Concat(session.Locations), session.Location.Length == 0 ? "All locations" : session.Location);
        category = NativeControls.Choice("Category", new[] { "All categories" }.Concat(session.Data.Lots.Where(v => v.AvailableQuantity > 0).Select(v => v.Category ?? "Uncategorised").Distinct().Order()), "All categories");
        Content = NativeControls.Card(NativeControls.Field("Find stock", search), NativeControls.Field("Location", location), NativeControls.Field("Category", category));
        search.TextChanged += (_, _) => Changed?.Invoke(); location.SelectedIndexChanged += (_, _) => { session.SelectLocation(Location); Changed?.Invoke(); }; category.SelectedIndexChanged += (_, _) => Changed?.Invoke();
    }
}
