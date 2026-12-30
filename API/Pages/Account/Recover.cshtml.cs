using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using PrepperApiModels;

namespace PrepperAPI.Pages.Account;

[EnableRateLimiting("accounts")]
internal sealed class RecoverModel(LocalAccountService accounts, SignInManager<LocalUser> signIn) : PageModel
{
    [BindProperty] public RecoverAccountRequest Input { get; set; } = new();
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return Page();
        var result = await accounts.RecoverAsync(Input, cancellationToken);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return Page();
        }
        await signIn.SignOutAsync();
        return RedirectToPage("/Account/Login", new { recovered = true });
    }
}
