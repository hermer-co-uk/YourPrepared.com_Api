using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal sealed class CatalogueStatusService(IMongoClient mongo, ILogger<CatalogueStatusService> logger)
{
    public async Task<FeatureCapability> ReadAsync(CancellationToken ct)
    {
        try
        {
            var database = mongo.GetDatabase("off");
            using var collections = await database.ListCollectionNamesAsync(
                new ListCollectionNamesOptions { Filter = new BsonDocument("name", "products") }, ct);
            var exists = false;
            while (await collections.MoveNextAsync(ct)) exists |= collections.Current.Any();
            var ready = exists && await database.GetCollection<BsonDocument>("products")
                .Find(FilterDefinition<BsonDocument>.Empty)
                .Project(Builders<BsonDocument>.Projection.Include("_id")).Limit(1).AnyAsync(ct);
            return new FeatureCapability(true, exists, ready, ready ? "available" : exists ? "empty" : "notConfigured");
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Unable to check the supplied product catalogue.");
            return new FeatureCapability(true, false, false, "unavailable");
        }
    }
}
