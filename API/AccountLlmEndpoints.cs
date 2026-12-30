using System.Security.Claims;
using MongoDB.Driver;
using PrepperApiModels;

internal static class AccountLlmEndpoints
{
    public static void MapAccountLlmEndpoints(this WebApplication app)
    {
        Map(app, "/api/account/llm", false);
        Map(app, "/api/admin/llm", true);
    }
    private static void Map(WebApplication app, string path, bool server)
    {
        var group = app.MapGroup(path).RequireAuthorization().AddEndpointFilter<LlmSettingsErrors>();
        if (server) group.RequireAuthorization("ServerAdministrator");
        group.MapGet("", async (ClaimsPrincipal user, HttpResponse response, AccountLlmSettingsService settings, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "no-store";
            return Results.Ok(await settings.ReadAsync(server ? AccountLlmSettingsService.ServerScope : AccountId(user), ct));
        });
        group.MapPut("", async (SaveLlmSettingsRequest request, ClaimsPrincipal user,
            HttpResponse response, AccountLlmSettingsService settings, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "no-store";
            return Results.Ok(await settings.SaveAsync(server ? AccountLlmSettingsService.ServerScope : AccountId(user), request, ct));
        });
        group.MapPost("/models", async (DiscoverLlmModelsRequest request, ClaimsPrincipal user,
            AccountLlmClient llm, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery,
            HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                try { await antiforgery.ValidateRequestAsync(context); }
                catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest("A valid antiforgery token is required."); }
            }
            return Results.Ok(await llm.ListModelsAsync(server ? AccountLlmSettingsService.ServerScope : AccountId(user), request, ct));
        }).RequireRateLimiting("accounts");
        group.MapPost("/test", async (ClaimsPrincipal user, AccountLlmClient llm, HttpResponse response, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "no-store";
            return Results.Ok(await llm.TestAsync(server ? AccountLlmSettingsService.ServerScope : AccountId(user), ct));
        }).RequireRateLimiting("accounts");
    }
    private static string AccountId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
internal sealed class LlmSettingsErrors(ILogger<LlmSettingsErrors> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try { return await next(context); }
        catch (ArgumentException exception) { return Results.BadRequest(exception.Message); }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning("Account AI settings could not be read or saved: {ErrorType}.", exception.GetType().Name);
            return Results.Problem(statusCode: 503, title: "Account AI settings are unavailable.");
        }
    }
}
