using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using PrepperApiModels;

namespace PrepperAPI.Pages.Account;

[EnableRateLimiting("accounts")]
internal sealed class LoginModel(MongoAccountStore store, SignInManager<LocalUser> signIn) : PageModel
{
    [BindProperty] public LocalLoginRequest Input { get; set; } = new();
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!await store.AdministratorExistsAsync(cancellationToken)) return RedirectToPage("/Setup");
        if (User.Identity?.IsAuthenticated == true) return RedirectToPage("/Admin/Index");
        return Page();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var result = await signIn.PasswordSignInAsync(Input.UserName.Trim(), Input.Password, false, lockoutOnFailure: true);
        if (result.Succeeded) return RedirectToPage("/Admin/Index");
        ModelState.AddModelError("", result.IsLockedOut
            ? "Too many failed attempts. Try again in 15 minutes, or use a recovery code."
            : "The username or password is incorrect.");
        return Page();
    }
}
