using PrepperApiModels;
namespace Prepper;
internal sealed class StashUiSession
{
    private readonly AppConnection connections;
    private string? activeId;
    private readonly ScreenWorkspace workspace;
    public StashUiSession(AppConnection connections, ScreenWorkspace workspace)
    {
        this.connections = connections; this.workspace = workspace;
        connections.Changed += () =>
        {
            var id = connections.Resetting ? null : connections.Active?.Id;
            if (activeId == id) return;
            activeId = id;
            Data = new("", [], [], [], DateTime.MinValue); Location = ""; Notice = null;
            BeginProduct(); Changed?.Invoke();
        };
    }
    public Uri ServerAddress => new(connections.Active?.Server ?? throw new InvalidOperationException("Join a server first."));
    public PrepperApiClient Api => connections.Resetting ? throw new OperationCanceledException("The app is resetting.") : PrepperApiClient.For(connections.Active ?? throw new InvalidOperationException("Join a server first."), connections);
    public PersonalSnapshot Data { get; private set; } = new("", [], [], [], DateTime.MinValue);
    public string Location { get; private set; } = "";
    public Product? SelectedProduct { get; set; }
    public LabelProductDraft? Draft { get; set; }
    public string? DraftBarcode { get; set; }
    public string? PhotoUrl { get; set; }
    public string? Notice { get; private set; }
    public bool Syncing { get; private set; }
    public event Action? Changed;
    public IEnumerable<StockLot> Stock => Data.Lots.Where(lot => lot.AvailableQuantity > 0
        && (Location.Length == 0 || (lot.Location ?? "Unspecified location") == Location));
    public string[] Locations => Data.Lots.Select(lot => lot.Location ?? "Unspecified location").Concat(workspace.Data.Locations.Select(value => value.Name)).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToArray();
    public string Status => Api.Status;
    public void SelectLocation(string value) { Location = value; Changed?.Invoke(); }
    public void Notify(string? value) { Notice = value; Changed?.Invoke(); }
    public async Task LoadLocalAsync()
    {
        if (connections.Resetting || connections.Active is null) return;
        var id = connections.Active.Id; var api = Api;
        var data = await api.ReadLocalAsync();
        if (!connections.Resetting && connections.Active?.Id == id) { Data = data; Changed?.Invoke(); }
    }
    public async Task RefreshAsync()
    {
        if (Syncing || connections.Resetting || connections.Active is null) return;
        var id = connections.Active.Id; var api = Api;
        Syncing = true; Changed?.Invoke();
        try
        {
            await api.SyncAsync(); var data = await api.ReadLocalAsync();
            if (!connections.Resetting && connections.Active?.Id == id) Data = data;
        }
        finally { Syncing = false; Changed?.Invoke(); }
    }
    public void BeginProduct(Product? product = null, LabelProductDraft? draft = null, string? barcode = null, string? photo = null)
    { SelectedProduct = product; Draft = draft; DraftBarcode = barcode; PhotoUrl = photo; }
}