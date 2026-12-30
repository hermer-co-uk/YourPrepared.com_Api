using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using MongoDB.Driver;
using PrepperApiModels;

internal static class HouseholdEndpoints
{
    public static void MapHouseholdEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/households")
            .RequireAuthorization().AddEndpointFilter<HouseholdErrors>();
        group.MapGet("/current", async (ClaimsPrincipal user, HouseholdStore households, CancellationToken ct) =>
        {
            var household = await households.ReadForUserAsync(user.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
            return household is null ? Results.NotFound() : Results.Ok(household);
        });
        group.MapPost("", async (SaveHouseholdRequest request, ClaimsPrincipal user, HouseholdStore households, Microsoft.AspNetCore.Identity.UserManager<LocalUser> users, CancellationToken ct) =>
        {
            if (!Valid(request)) return Results.BadRequest("Use a household name of 1–100 characters.");
            var account = await users.GetUserAsync(user);
            if (account is null || (!account.IsServerAdministrator && !account.CanCreateHousehold)) return Results.Forbid();
            var result = await households.CreateAsync(user.FindFirstValue(ClaimTypes.NameIdentifier)!, request.Name, ct);
            await households.LinkPersonAsync(account.Id, result.Household.Id, ct);
            return result.Created ? Results.Created("/api/households/current", result.Household) : Results.Ok(result.Household);
        });
        group.MapPut("/current", async (SaveHouseholdRequest request, ClaimsPrincipal user, HouseholdStore households, CancellationToken ct) =>
        {
            if (!Valid(request)) return Results.BadRequest("Use a household name of 1–100 characters.");
            var household = await households.RenameAsync(user.FindFirstValue(ClaimTypes.NameIdentifier)!, request.Name, ct);
            return household is null ? Results.NotFound() : Results.Ok(household);
        });
    }

    private static bool Valid(object request) => Validator.TryValidateObject(request, new ValidationContext(request), [], true);
}

internal sealed class HouseholdErrors(ILogger<HouseholdErrors> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try { return await next(context); }
        catch (HouseholdConflictException exception) { return Results.Conflict(exception.Message); }
        catch (ArgumentException exception) { return Results.BadRequest(exception.Message); }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Unable to access the household.");
            return Results.Problem(statusCode: 503, title: "Household storage is unavailable.");
        }
    }
}
