using Microsoft.AspNetCore.Mvc.RazorPages;
using PrepperApiModels;
namespace PrepperAPI.Pages.Admin;
internal sealed class MapsModel(MapPackStore store) : PageModel
{
    public string DirectoryPath => store.DirectoryPath;
    public OfflineMapRegion[] Regions { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) => Regions = await store.ListAsync(ct);
}
