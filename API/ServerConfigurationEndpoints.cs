using PrepperApiModels;
internal static class ServerConfigurationEndpoints
{
    public static void MapServerConfigurationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/server").RequireAuthorization("ServerAdministrator");
        group.MapGet("", async (ServerConfigurationStore settings, CancellationToken ct) => Results.Ok(await settings.ReadAsync(ct)));
        group.MapPut("", async (SaveServerConfigurationRequest request, ServerConfigurationStore settings, CancellationToken ct) =>
        {
            try { return Results.Ok(await settings.SaveAsync(request, ct)); }
            catch (ArgumentException error) { return Results.BadRequest(error.Message); }
        });
    }
}