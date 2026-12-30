using Microsoft.AspNetCore.Mvc.RazorPages;
using PrepperApiModels;
namespace PrepperAPI.Pages.Admin;
internal sealed class IndexModel(ServerCapabilitiesService capabilities, ServerConfigurationStore settings,
    AccountLlmSettingsService ai) : PageModel
{
    public ServerCapabilities Capabilities { get; private set; } = null!;
    public ServerConfiguration Server { get; private set; } = null!;
    public AccountLlmSettings AiSettings { get; private set; } = null!;
    public bool AccountSetupRequired => !Server.RecoveryCodesSaved && !Server.SetupCompleted;
    public bool ServerSetupRequired => !Server.SetupCompleted || string.IsNullOrEmpty(Server.PublicUrl);
    public async Task OnGetAsync(CancellationToken ct)
    {
        Server = await settings.ReadAsync(ct);
        AiSettings = await ai.ReadAsync(AccountLlmSettingsService.ServerScope, ct);
        Capabilities = await capabilities.ReadAsync(ct);
    }
}