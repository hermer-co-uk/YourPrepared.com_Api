using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PrepperApiModels;
using QRCoder;
namespace PrepperAPI.Pages.Admin;
internal sealed class InviteModel(InvitationService invitations) : PageModel
{
    [BindProperty] public CreateInvitationRequest Input { get; set; } = new();
    public InvitationChoices Choices { get; private set; } = new([], []);
    public CreatedInvitation? Invitation { get; private set; }
    public string? QrDataUrl { get; private set; }
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        try { Choices = await invitations.ChoicesAsync(ct); return Page(); }
        catch (InvalidOperationException) { return RedirectToPage("/Admin/Index"); }
    }
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        try
        {
            Choices = await invitations.ChoicesAsync(ct);
            if (!ModelState.IsValid) return Page();
            Invitation = await invitations.CreateAsync(Input, ct);
            using var data = QRCodeGenerator.GenerateQrCode(Invitation.InviteLink, QRCodeGenerator.ECCLevel.M);
            using var svg = new SvgQRCode(data);
            QrDataUrl = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg.GetGraphic(6)));
            return Page();
        }
        catch (ArgumentException error) { ModelState.AddModelError("", error.Message); return Page(); }
        catch (InvalidOperationException) { return RedirectToPage("/Admin/Index"); }
    }
}