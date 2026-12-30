namespace Prepper;

internal sealed class SyncStatusPage(PrepperApiClient api) : InventoryPage("Sync details")
{
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RunAsync(RefreshAsync);
    }

    private async Task RefreshAsync()
    {
        await api.SyncAsync();
        Fields.Clear();
        Fields.Add(new Label { Text = api.Status });
        Fields.Add(Action("Sync now", RefreshAsync));
        foreach (var issue in await api.IssuesAsync())
        {
            var description = issue.Product?.Name ?? issue.Receipt?.ProductId ?? issue.LotId ?? "Stock change";
            Fields.Add(Section(description));
            Fields.Add(new Label { Text = issue.Error });
            Fields.Add(Action("Discard this local change", async () =>
            {
                if (await DisplayAlertAsync("Discard change", "Remove this rejected change from this phone?", "Discard", "Cancel"))
                {
                    await api.DiscardAsync(issue.Id);
                    await RefreshAsync();
                }
            }));
        }
    }
}
