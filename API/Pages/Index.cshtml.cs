using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PrepperAPI.Pages;

internal sealed class IndexModel(MongoAccountStore accounts) : PageModel
{
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!await accounts.AdministratorExistsAsync(cancellationToken)) return RedirectToPage("/Setup");
        return RedirectToPage(User.Identity?.IsAuthenticated == true ? "/Admin/Index" : "/Account/Login");
    }
}
