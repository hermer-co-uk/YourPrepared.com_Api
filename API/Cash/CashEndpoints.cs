using System.Security.Claims;
using MongoDB.Driver;
using PrepperApiModels;
internal static class CashEndpoints
{
    public static void MapCashEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/cash").RequireAuthorization().AddEndpointFilter<CashErrors>();
        group.MapGet("", (ClaimsPrincipal user, CashStore cash, CancellationToken ct) => cash.Read(user, ct));
        group.MapPost("/stashes", (ClaimsPrincipal user, CreateCashStashRequest request, CashStore cash, CancellationToken ct) => cash.Create(user, request, ct));
        group.MapPost("/stashes/{id}/adjust", (ClaimsPrincipal user, string id, AdjustCashRequest request, CashStore cash, CancellationToken ct) => cash.Adjust(user, id, request, ct));
        group.MapPost("/stashes/{id}/location", (ClaimsPrincipal user, string id, RevealCashHintRequest request, CashStore cash, CancellationToken ct) => cash.Reveal(user, id, request, ct)).RequireRateLimiting("accounts");
        group.MapGet("/access", (ClaimsPrincipal user, CashStore cash, CancellationToken ct) => cash.Members(user, ct));
        group.MapPut("/access/{userId}", async (ClaimsPrincipal user, string userId, CashAccessRequest request, CashStore cash, CancellationToken ct) => { await cash.Grant(user, userId, request, ct); return Results.NoContent(); });
    }
}
internal sealed class CashErrors : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        try { return await next(context); }
        catch (UnauthorizedAccessException) { return Results.Problem(statusCode: 403, title: "Cash access is not allowed or the PIN is incorrect."); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (ArgumentException e) { return Results.BadRequest(e.Message); }
        catch (CashConflictException e) { return Results.Conflict(e.Message); }
        catch (CashLockedException) { return Results.Problem(statusCode: 429, title: "Too many incorrect PINs. Try again in five minutes."); }
        catch (Exception e) when (e is MongoException or TimeoutException) { return Results.Problem(statusCode: 503, title: "Cash storage is unavailable."); }
    }
}
