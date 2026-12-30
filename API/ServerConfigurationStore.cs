using MongoDB.Driver;
using PrepperApiModels;

internal sealed class ServerConfigurationStore(IMongoClient mongo)
{
    private const string ConfigurationId = "server";
    private readonly IMongoCollection<ServerConfiguration> _settings =
        mongo.GetDatabase("prepper").GetCollection<ServerConfiguration>("serverConfiguration");

    public async Task CompleteSetupAsync(CancellationToken cancellationToken)
    {
        await ReadAsync(cancellationToken);
        await _settings.UpdateOneAsync(value => value.Id == ConfigurationId,
            Builders<ServerConfiguration>.Update.Set(value => value.RecoveryCodesSaved, true),
            cancellationToken: cancellationToken);
    }

    public async Task<ServerConfiguration> SaveAsync(SaveServerConfigurationRequest request, CancellationToken ct)
    {
        if (!Uri.TryCreate(request.PublicUrl?.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || request.PublicUrl.Length > 512)
            throw new ArgumentException("Enter an HTTP or HTTPS server URL without credentials, a query or a fragment.");
        if (request.HouseholdMode is not ("single" or "multi")) throw new ArgumentException("Choose single or multiple households.");
        var current = await ReadAsync(ct);
        if (!current.RecoveryCodesSaved && !current.SetupCompleted)
            throw new ArgumentException("Confirm your recovery codes are saved before configuring the server.");
        return await _settings.FindOneAndUpdateAsync(value => value.Id == ConfigurationId,
            Builders<ServerConfiguration>.Update.Set(value => value.PublicUrl, uri.AbsoluteUri.TrimEnd('/'))
                .Set(value => value.HouseholdMode, request.HouseholdMode).Set(value => value.SetupCompleted, true),
            new FindOneAndUpdateOptions<ServerConfiguration> { ReturnDocument = ReturnDocument.After }, ct);
    }

    public async Task<ServerConfiguration> ReadAsync(CancellationToken cancellationToken)
    {
        var filter = Builders<ServerConfiguration>.Filter.Eq(settings => settings.Id, ConfigurationId);
        var defaults = Builders<ServerConfiguration>.Update
            .SetOnInsert(settings => settings.SchemaVersion, 1)
            .SetOnInsert(settings => settings.SetupCompleted, false)
            .SetOnInsert(settings => settings.HouseholdMode, "single")
            .SetOnInsert(settings => settings.RegistrationAllowed, false)
            .SetOnInsert(settings => settings.CreatedAtUtc, DateTime.UtcNow);

        try
        {
            // A single atomic upsert handles first use without resetting existing installation settings.
            return await _settings.FindOneAndUpdateAsync(filter, defaults,
                new FindOneAndUpdateOptions<ServerConfiguration>
                {
                    IsUpsert = true,
                    ReturnDocument = ReturnDocument.After
                }, cancellationToken);
        }
        catch (MongoCommandException exception) when (exception.Code == 11000)
        {
            // Another API instance may have inserted the same singleton during first-run discovery.
            return await _settings.Find(filter).SingleAsync(cancellationToken);
        }
    }
}

