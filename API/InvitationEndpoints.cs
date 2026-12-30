using Microsoft.AspNetCore.Identity;
using PrepperApiModels;
internal static class InvitationEndpoints
{
    public static void MapInvitationEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin/invitations").RequireAuthorization("ServerAdministrator");
        admin.MapGet("/choices", async (InvitationService invitations, CancellationToken ct) =>
        {
            try { return Results.Ok(await invitations.ChoicesAsync(ct)); }
            catch (InvalidOperationException error) { return Results.Conflict(error.Message); }
        });
        admin.MapPost("", async (CreateInvitationRequest request, InvitationService invitations, HttpResponse response, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "no-store";
            try { return Results.Ok(await invitations.CreateAsync(request, ct)); }
            catch (ArgumentException error) { return Results.BadRequest(error.Message); }
            catch (InvalidOperationException error) { return Results.Conflict(error.Message); }
        });
        app.MapPost("/api/invitations/preview", async (RedeemInvitationRequest request, InvitationService invitations,
            HttpResponse response, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "no-store";
            InvitationPreview? preview;
            try { preview = await invitations.PreviewAsync(request.Token, ct); }
            catch (InvalidOperationException) { return Results.Unauthorized(); }
            return preview is null ? Results.Unauthorized() : Results.Ok(preview);
        }).RequireRateLimiting("accounts");
        app.MapPost("/api/invitations/redeem", async (RedeemInvitationRequest request, InvitationService invitations,
            SignInManager<LocalUser> signIn, HttpResponse response, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "no-store";
            LocalUser? user;
            try { user = await invitations.RedeemAsync(request.Token, ct); }
            catch (InvalidOperationException) { return Results.Unauthorized(); }
            return user is null ? Results.Unauthorized() : Results.SignIn(await signIn.CreateUserPrincipalAsync(user),
                authenticationScheme: IdentityConstants.BearerScheme);
        }).RequireRateLimiting("accounts");
    }
}