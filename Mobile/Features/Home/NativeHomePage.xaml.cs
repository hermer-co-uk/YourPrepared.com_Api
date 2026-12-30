namespace Prepper;

internal sealed partial class NativeHomePage : NativeScreen
{
    public NativeHomePage(NativeAppNavigator app) : base(app, "YourPrepared", "Your household stock and preparedness")
    {
        InitializeComponent();
        var settings = new ToolbarItem { Text = "Settings" };
        settings.Clicked += async (_, _) => await Run(() => App.OpenAsync("/settings"));
        ToolbarItems.Add(settings);
    }

    private async void Navigate_Clicked(object? sender, EventArgs args)
    {
        if (sender is Button { CommandParameter: string route }) await Run(() => App.OpenAsync(route));
    }
    private async void Sync_Clicked(object? sender, EventArgs args) => await Run(LoadAsync);
    private void Changed() => Dispatcher.Dispatch(Render);
    protected override void OnAppearing()
    {
        App.Session.Changed -= Changed;
        App.Session.Changed += Changed;
        base.OnAppearing();
    }
    protected override void OnDisappearing()
    {
        App.Session.Changed -= Changed;
        base.OnDisappearing();
    }
    protected override async Task LoadAsync()
    {
        _ = App.Cash.TrySyncAsync();
        await App.Workspace.LoadAsync();
        await App.Session.LoadLocalAsync();
        Render();
        await App.Session.RefreshAsync();
        EnsureCurrent();
        Render();
    }
    private void Render()
    {
        if (App.Connection.Resetting || App.Connection.Active is null) return;
        Summary.Clear();
        var session = App.Session;
        HouseholdHeading.Text = App.Connection.Active.HouseholdName ?? "Your household";
        SavedNotice.Text = session.Notice;
        SavedNotice.IsVisible = session.Notice is not null;
        var food = session.Data.Lots.Where(l => l.AvailableQuantity > 0 && l.Category == "Food").ToArray();
        var known = food.Select(l => FoodEnergy.Kcal(session.Data.Products.FirstOrDefault(p => p.Id == l.ProductId), l.AvailableQuantity, l.Unit)).ToArray();
        Summary.Add(NativeControls.Card(NativeControls.Text("Preparedness overview", true),
            NativeControls.Text($"Food: {known.Where(v => v.HasValue).Sum(v => v!.Value):N0} recorded kcal"),
            NativeControls.Text($"{known.Count(v => v is null)} food batches need nutrition or package details."),
            NativeControls.Text("Water, power and critical-medicine coverage will follow their feature implementation.")));
        Summary.Add(NativeControls.Text(session.Status));
    }
}

