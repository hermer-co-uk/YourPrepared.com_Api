using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using PrepperApiModels;

namespace PrepperAPI.Pages.Admin;

[EnableRateLimiting("accounts")]
internal sealed class PasswordModel(UserManager<LocalUser> users, SignInManager<LocalUser> signIn) : PageModel
{
    [BindProperty] public ChangeLocalPasswordRequest Input { get; set; } = new();
    public bool Saved { get; private set; }
    public void OnGet() { }
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = (await users.GetUserAsync(User))!;
        if (!(await signIn.CheckPasswordSignInAsync(user, Input.CurrentPassword, lockoutOnFailure: true)).Succeeded)
        { ModelState.AddModelError("", "Current password not accepted. Check it or try again after any lockout expires."); return Page(); }
        var result = await users.ChangePasswordAsync(user, Input.CurrentPassword, Input.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return Page();
        }
        await signIn.RefreshSignInAsync(user);
        Input = new(); ModelState.Clear(); Saved = true;
        return Page();
    }
}
