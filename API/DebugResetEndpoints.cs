#if DEBUG
using MongoDB.Driver;

internal static class DebugResetEndpoints
{
    public static void MapDebugResetEndpoints(this WebApplication app)
    {
        app.MapGet("/api/reset", async (IMongoClient mongo, CatalogueImportService imports,
            HttpResponse response, CancellationToken ct) =>
        {
            response.Headers.CacheControl = "no-store";
            var reset = await imports.TryResetPersonalDataAsync(async token =>
            {
                // Restrict reset to personal/setup data. Never enumerate or drop databases.
                var database = mongo.GetDatabase("prepper");
                using var cursor = await database.ListCollectionNamesAsync(cancellationToken: token);
                var collections = await cursor.ToListAsync(token);
                foreach (var name in collections)
                {
                    // Keep encryption keys: the running process caches them, and newly created
                    // accounts/settings must still decrypt correctly after the next restart.
                    if (name == "dataProtectionKeys" || name.StartsWith("system.", StringComparison.Ordinal)) continue;
                    await database.DropCollectionAsync(name, token);
                }
            }, ct);
            return reset
                ? Results.Ok(new { message = "Personal data and server setup reset. Open /Setup to start again. The product catalogue is unchanged." })
                : Results.Conflict("Wait for the catalogue import to finish before resetting.");
        }).AllowAnonymous();
    }
}
#endif
