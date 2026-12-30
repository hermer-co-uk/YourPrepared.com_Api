using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using PrepperApiModels;

internal static class LocalAccountEndpoints
{
    public static void MapLocalAccountEndpoints(this WebApplication app)
    {
        app.MapPost("/api/auth/login", LoginAsync).RequireRateLimiting("accounts");
        app.MapPost("/api/auth/refresh", RefreshAsync).RequireRateLimiting("accounts");
        app.MapPost("/api/auth/recover", RecoverAsync).RequireRateLimiting("accounts");
        app.MapGet("/api/auth/me", async (System.Security.Claims.ClaimsPrincipal principal, UserManager<LocalUser> users) =>
        {
            var user = (await users.GetUserAsync(principal))!;
            return Results.Ok(new LocalAccountSummary(user.Id, user.UserName!, user.IsServerAdministrator) { CanCreateHousehold = user.CanCreateHousehold });
        }).RequireAuthorization();
    }

    private static async Task<IResult> LoginAsync(LocalLoginRequest request, UserManager<LocalUser> users, SignInManager<LocalUser> signIn)
    {
        if (!Valid(request)) return Results.BadRequest("Provide a username and password.");
        var user = await users.FindByNameAsync(request.UserName.Trim());
        if (user is null || !(await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true)).Succeeded)
            return Results.Unauthorized();
        return Results.SignIn(await signIn.CreateUserPrincipalAsync(user), authenticationScheme: IdentityConstants.BearerScheme);
    }

    private static async Task<IResult> RefreshAsync(
        RefreshSessionRequest request, IOptionsMonitor<BearerTokenOptions> options, SignInManager<LocalUser> signIn)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken) || request.RefreshToken.Length > 16384)
            return Results.Unauthorized();
        var ticket = options.Get(IdentityConstants.BearerScheme).RefreshTokenProtector.Unprotect(request.RefreshToken);
        if (ticket?.Properties.ExpiresUtc is not { } expires || expires <= DateTimeOffset.UtcNow
            || await signIn.ValidateSecurityStampAsync(ticket.Principal) is not { } user)
            return Results.Unauthorized();
        return Results.SignIn(await signIn.CreateUserPrincipalAsync(user), authenticationScheme: IdentityConstants.BearerScheme);
    }

    private static async Task<IResult> RecoverAsync(
        RecoverAccountRequest request, LocalAccountService accounts, CancellationToken cancellationToken)
    {
        if (!Valid(request)) return Results.BadRequest("Provide a username, recovery code and matching password of 12–128 characters.");
        var result = await accounts.RecoverAsync(request, cancellationToken);
        return result.Succeeded ? Results.NoContent() : Results.BadRequest("Recovery failed. Check the details and use an unused recovery code.");
    }

    private static bool Valid(object value) => Validator.TryValidateObject(value, new ValidationContext(value), [], true);
}
