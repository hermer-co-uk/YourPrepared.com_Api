using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal static class SyncEndpoints
{
    public static void MapSyncEndpoints(this WebApplication app) =>
        app.MapGet("/api/sync", ReadAsync);

    private static async Task<IResult> ReadAsync(
        IMongoClient mongo, ProductCatalog catalog, ProductNutritionStore nutritionStore, System.Security.Claims.ClaimsPrincipal user, StashIdentityStore stashIdentity, HouseholdStore households, ILogger<PersonalSnapshot> logger, CancellationToken cancellationToken)
    {
        try
        {
            var database = mongo.GetDatabase("prepper");
            var stashId = await stashIdentity.ReadAsync(cancellationToken);
            var household = await households.ReadAsync(cancellationToken);
            var rawLots = await database.GetCollection<BsonDocument>("stockLots")
                .Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(cancellationToken);
            var lots = rawLots.Select(document => MongoDB.Bson.Serialization.BsonSerializer.Deserialize<StockLot>(document)).ToArray();
            var products = await catalog.ReadPersonalProductsAsync(lots.Select(lot => lot.ProductId), cancellationToken);
            products = await nutritionStore.ApplyAllAsync(user, products, cancellationToken);
            var categories = products.ToDictionary(product => product.Id!, product => product.Category);
            lots = lots.Select(lot => lot with
            {
                Category = lot.Category ?? categories.GetValueOrDefault(lot.ProductId, "Uncategorised")
            }).ToArray();

            var removals = new List<StockRemoval>();
            foreach (var lot in rawLots)
            {
                if (!lot.TryGetValue("Removals", out var entries) || !entries.IsBsonArray)
                {
                    continue;
                }

                foreach (var entry in entries.AsBsonArray.Select(value => value.AsBsonDocument))
                {
                    removals.Add(new StockRemoval(lot["_id"].AsString,
                        Guid.Parse(entry["RequestId"].AsString), entry["Quantity"].AsDecimal,
                        entry["RemovedAtUtc"].ToUniversalTime()));
                }
            }

            return Results.Ok(new PersonalSnapshot(stashId,
                products, lots, removals.ToArray(), DateTime.UtcNow) { HouseholdId = household?.Id });
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Unable to synchronise the personal stash.");
            return Results.Problem(statusCode: 503, title: "Stash synchronisation is unavailable.");
        }
    }
}


