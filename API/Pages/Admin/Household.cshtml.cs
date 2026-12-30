using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
namespace PrepperAPI.Pages.Admin;
internal sealed class HouseholdModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Admin/Index");
    public IActionResult OnPostCreate() => RedirectToPage("/Admin/Index");
}