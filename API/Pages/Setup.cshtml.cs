using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using PrepperApiModels;

namespace PrepperAPI.Pages;

[EnableRateLimiting("accounts")]
internal sealed class SetupModel(
    MongoAccountStore store, LocalAccountService accounts, SignInManager<LocalUser> signIn) : PageModel
{
    [BindProperty] public CreateAdministratorRequest Input { get; set; } = new();
    public string[] Codes { get; private set; } = [];
    public bool AdministratorExists { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (await store.AdministratorExistsAsync(cancellationToken))
            return RedirectToPage(User.Identity?.IsAuthenticated == true ? "/Admin/Index" : "/Account/Login");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        AdministratorExists = await store.AdministratorExistsAsync(cancellationToken);
        if (AdministratorExists)
        {
            Response.StatusCode = 409;
            ModelState.AddModelError("", "An administrator already exists. Sign in instead.");
            return Page();
        }
        if (!ModelState.IsValid) return Page();
        var created = await accounts.CreateAdministratorAsync(Input, cancellationToken);
        if (!created.Result.Succeeded)
        {
            foreach (var error in created.Result.Errors) ModelState.AddModelError("", error.Description);
            return Page();
        }
        await signIn.SignInAsync(created.User!, isPersistent: false);
        Codes = created.Codes;
        Input = new();
        ModelState.Clear();
        return Page();
    }
}
