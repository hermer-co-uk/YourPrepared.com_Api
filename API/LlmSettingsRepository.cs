using MongoDB.Bson;
using MongoDB.Driver;

internal interface ILlmSettingsRepository
{
    Task<BsonDocument?> ReadAsync(string accountId, CancellationToken ct);
    Task WriteAsync(string accountId, BsonDocument settings, CancellationToken ct);
}

internal sealed class MongoLlmSettingsRepository(IMongoClient mongo) : ILlmSettingsRepository
{
    private readonly IMongoCollection<BsonDocument> _settings =
        mongo.GetDatabase("prepper").GetCollection<BsonDocument>("accountLlmSettings");
    public async Task<BsonDocument?> ReadAsync(string accountId, CancellationToken ct) =>
        await _settings.Find(new BsonDocument("_id", accountId)).FirstOrDefaultAsync(ct);
    public Task WriteAsync(string accountId, BsonDocument settings, CancellationToken ct) =>
        _settings.ReplaceOneAsync(new BsonDocument("_id", accountId), settings,
            new ReplaceOptions { IsUpsert = true }, ct);
}
