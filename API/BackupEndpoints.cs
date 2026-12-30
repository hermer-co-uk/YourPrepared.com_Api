using MongoDB.Driver;

internal static class BackupEndpoints
{
    public static void MapBackupEndpoints(this WebApplication app) =>
        app.MapGet("/api/backup", DownloadAsync).RequireAuthorization("ServerAdministrator");

    private static async Task<IResult> DownloadAsync(
        IMongoClient mongo, ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("Backup");
        try
        {
            var archive = await MongoBackup.CreateAsync(mongo.GetDatabase("prepper"), cancellationToken);
            return Results.File(archive, "application/zip",
                $"prepper-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.zip");
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Unable to export the Prepper database.");
            return Results.Problem(statusCode: 503, title: "Database backup is unavailable.");
        }
        catch (IOException exception)
        {
            logger.LogError(exception, "Unable to create the database backup archive.");
            return Results.Problem(statusCode: 500, title: "Unable to create the backup archive.");
        }
    }
}

