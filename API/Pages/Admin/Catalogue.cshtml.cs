using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PrepperApiModels;

namespace PrepperAPI.Pages.Admin;

internal sealed class CatalogueModel(CatalogueImportService imports, CatalogueStatusService catalogue) : PageModel
{
    [BindProperty] public string DownloadUrl { get; set; } = "https://static.openfoodfacts.org/data/openfoodfacts-mongodbdump.gz";
    public CatalogueImportStatus Import { get; private set; } = new();
    public bool Installed { get; private set; }
    public async Task OnGetAsync(CancellationToken ct) => await LoadAsync(ct);
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        await LoadAsync(ct);
        if (!ModelState.IsValid) return Page();
        try { await imports.QueueAsync(DownloadUrl, ct); return RedirectToPage(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        { ModelState.AddModelError("", error.Message); return Page(); }
    }
    private async Task LoadAsync(CancellationToken ct)
    { Import = imports.Read(); Installed = (await catalogue.ReadAsync(ct)).Ready; }
}