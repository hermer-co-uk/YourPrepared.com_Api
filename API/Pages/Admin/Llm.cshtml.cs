using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using MongoDB.Driver;
using PrepperApiModels;

namespace PrepperAPI.Pages.Admin;

[EnableRateLimiting("accounts")]
internal sealed class LlmModel(AccountLlmSettingsService settings, AccountLlmClient llm) : PageModel
{
    [BindProperty] public SaveLlmSettingsRequest Input { get; set; } = new();
    public AccountLlmSettings Settings { get; private set; } = new("", "", "chatCompletions", false, false);
    public LlmConnectionTestResult? TestResult { get; private set; }
    private string AccountId => AccountLlmSettingsService.ServerScope;

    public async Task OnGetAsync(CancellationToken ct)
    {
        await LoadAsync(ct);
        if (TempData["LlmTestMessage"] is string message)
            TestResult = new LlmConnectionTestResult(TempData["LlmTestSuccess"] is true, message)
            { Reply = TempData["LlmTestReply"] as string, Model = TempData["LlmTestModel"] as string, RequestUrl = TempData["LlmTestUrl"] as string };
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        Settings = await settings.ReadAsync(AccountId, ct);
        if (!ModelState.IsValid) return Page();
        try { await settings.SaveAsync(AccountId, Input, ct); }
        catch (ArgumentException exception) { ModelState.AddModelError("", exception.Message); return Page(); }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        { ModelState.AddModelError("", "Your AI settings could not be saved. Check the database connection."); return Page(); }
        Input.ApiKey = null;
        TempData["Notice"] = "Server endpoint credentials have been saved.";
        if (Input.Enabled)
        {
            var result = await llm.TestAsync(AccountId, ct);
            TempData["LlmTestSuccess"] = result.Success;
            TempData["LlmTestMessage"] = result.Message;
            TempData["LlmTestReply"] = result.Reply is { Length: > 2000 } reply ? reply[..2000] : result.Reply;
            TempData["LlmTestModel"] = result.Model;
            TempData["LlmTestUrl"] = result.RequestUrl;
        }
        else TempData["Notice"] = "Server endpoint credentials have been saved. Enable server AI to test the connection.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostTestAsync(CancellationToken ct)
    {
        ModelState.Clear();
        await LoadAsync(ct);
        TestResult = await llm.TestAsync(AccountId, ct);
        return Page();
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        Settings = await settings.ReadAsync(AccountId, ct);
        Input = new SaveLlmSettingsRequest
        {
            EndpointUrl = Settings.EndpointUrl, Model = Settings.Model,
            ApiFormat = Settings.ApiFormat, Enabled = Settings.Configured ? Settings.Enabled : true
        };
    }
}
