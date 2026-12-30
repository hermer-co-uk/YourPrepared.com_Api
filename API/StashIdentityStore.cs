using MongoDB.Bson;
using MongoDB.Driver;

internal sealed class StashIdentityStore(IMongoClient mongo)
{
    private readonly IMongoCollection<BsonDocument> _metadata =
        mongo.GetDatabase("prepper").GetCollection<BsonDocument>("metadata");

    public async Task<string> ReadAsync(CancellationToken cancellationToken)
    {
        var filter = new BsonDocument("_id", "stash");
        BsonDocument identity;
        try
        {
            identity = await _metadata.FindOneAndUpdateAsync(filter,
                new BsonDocument("$setOnInsert", new BsonDocument("StashId", Guid.NewGuid().ToString("D"))),
                new FindOneAndUpdateOptions<BsonDocument> { IsUpsert = true, ReturnDocument = ReturnDocument.After },
                cancellationToken);
        }
        catch (MongoCommandException exception) when (exception.Code == 11000)
        {
            identity = await _metadata.Find(filter).SingleAsync(cancellationToken);
        }
        // Never replace an existing identity: phones use this to distinguish their offline stash.
        return identity["StashId"].AsString;
    }
}
