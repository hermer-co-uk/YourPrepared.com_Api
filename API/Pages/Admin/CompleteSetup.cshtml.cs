using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PrepperAPI.Pages.Admin;

internal sealed class CompleteSetupModel(ServerConfigurationStore settings) : PageModel
{
    [BindProperty] public bool Saved { get; set; }
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!Saved) { ModelState.AddModelError("", "Save your recovery codes before continuing."); return Page(); }
        await settings.CompleteSetupAsync(cancellationToken);
        return RedirectToPage("/Admin/Server");
    }
}

