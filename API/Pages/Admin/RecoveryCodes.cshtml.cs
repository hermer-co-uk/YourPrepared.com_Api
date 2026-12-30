using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace PrepperAPI.Pages.Admin;

[EnableRateLimiting("accounts")]
internal sealed class RecoveryCodesModel(UserManager<LocalUser> users, SignInManager<LocalUser> signIn, LocalAccountService accounts) : PageModel
{
    [BindProperty, Required, StringLength(128), DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";
    public string[] Codes { get; private set; } = [];
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = (await users.GetUserAsync(User))!;
        if (!(await signIn.CheckPasswordSignInAsync(user, CurrentPassword, lockoutOnFailure: true)).Succeeded)
        {
            ModelState.AddModelError("", "Password not accepted. Check it or try again after any lockout expires.");
            return Page();
        }
        var result = await accounts.ReplaceRecoveryCodesAsync(user);
        if (!result.Result.Succeeded) { ModelState.AddModelError("", "The codes could not be replaced. Try again."); return Page(); }
        Codes = result.Codes;
        CurrentPassword = "";
        ModelState.Clear();
        return Page();
    }
}
