using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PrepperApiModels;

namespace PrepperAPI.Pages.Admin;
internal sealed class ServerModel(ServerConfigurationStore settings) : PageModel
{
    [BindProperty] public SaveServerConfigurationRequest Input { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var current = await settings.ReadAsync(ct);
        if (!current.RecoveryCodesSaved && !current.SetupCompleted) return RedirectToPage("/Admin/CompleteSetup");
        Input = new() { PublicUrl = current.PublicUrl ?? "", HouseholdMode = current.HouseholdMode };
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid) return Page();
        try { await settings.SaveAsync(Input, ct); }
        catch (ArgumentException error) { ModelState.AddModelError("", error.Message); return Page(); }
        return RedirectToPage("/Admin/Index");
    }
}