using MongoDB.Driver;

internal static class CapabilitiesEndpoints
{
    public static void MapCapabilitiesEndpoints(this WebApplication app) =>
        app.MapGet("/api/capabilities", ReadAsync);

    private static async Task<IResult> ReadAsync(
        HttpResponse response, ServerCapabilitiesService capabilities,
        ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        response.Headers.CacheControl = "no-store";
        try
        {
            return Results.Ok(await capabilities.ReadAsync(cancellationToken));
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            loggerFactory.CreateLogger("Capabilities")
                .LogWarning(exception, "Unable to read the server configuration.");
            return Results.Problem(statusCode: 503, title: "Server capabilities are unavailable.",
                detail: "The server configuration could not be read. Try again when the database is available.");
        }
    }
}
