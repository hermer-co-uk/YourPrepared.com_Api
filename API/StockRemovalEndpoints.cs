using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal static class StockRemovalEndpoints
{
    public static void MapStockRemovalEndpoints(this WebApplication app)
    {
        app.MapGet("/api/stock/lots", ListAsync);
        app.MapPost("/api/stock/lots/{id:guid}/remove", RemoveAsync);
    }

    private static async Task<IResult> ListAsync(
        string? productId, IMongoCollection<StockLot> lots, ProductCatalog catalog,
        ILogger<StockLot> logger, CancellationToken cancellationToken)
    {
        try
        {
            FilterDefinition<StockLot> filter = new BsonDocumentFilterDefinition<StockLot>(
                new BsonDocument("$expr", new BsonDocument("$gt", new BsonArray { AvailableQuantity(), 0 })));
            if (!string.IsNullOrWhiteSpace(productId))
            {
                filter &= Builders<StockLot>.Filter.Eq(lot => lot.ProductId, productId.Trim());
            }

            var stock = await lots.Find(filter).SortBy(lot => lot.ReceivedAtUtc).ToListAsync(cancellationToken);
            var categories = new Dictionary<string, string>();
            for (var index = 0; index < stock.Count; index++)
            {
                var lot = stock[index];
                if (lot.Category is not null)
                {
                    continue;
                }

                if (!categories.TryGetValue(lot.ProductId, out var category))
                {
                    var product = await catalog.FindByIdAsync(lot.ProductId, cancellationToken);
                    category = product?.Category ?? "Uncategorised";
                    categories.Add(lot.ProductId, category);
                }

                stock[index] = lot with { Category = category };
            }

            return Results.Ok(stock);
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Unable to list stock in MongoDB.");
            return StockUnavailable();
        }
    }

    private static async Task<IResult> RemoveAsync(
        Guid id, RemoveStockRequest request, IMongoCollection<StockLot> lots, ILogger<StockLot> logger,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty || request.Quantity <= 0)
        {
            return Results.BadRequest("Provide a request ID and a positive quantity.");
        }

        var lotId = id.ToString("D");
        var operationId = request.RequestId.ToString("D");
        var amount = new BsonDecimal128((Decimal128)request.Quantity);
        var filter = new BsonDocument
        {
            { "_id", lotId },
            { "Removals.RequestId", new BsonDocument("$ne", operationId) },
            { "$expr", new BsonDocument("$gte", new BsonArray { AvailableQuantity(), amount }) }
        };
        if (decimal.Truncate(request.Quantity) != request.Quantity)
        {
            filter.Add(nameof(StockLot.Unit), new BsonDocument("$ne", "each"));
        }

        var movement = new BsonDocument
        {
            { "RequestId", operationId },
            { "Quantity", amount },
            { "RemovedAtUtc", new BsonDateTime(DateTime.UtcNow) }
        };
        PipelineDefinition<StockLot, StockLot> update = new BsonDocument[]
        {
            new("$set", new BsonDocument
            {
                { nameof(StockLot.RemainingQuantity), new BsonDocument("$subtract", new BsonArray { AvailableQuantity(), amount }) },
                { "Removals", new BsonDocument("$concatArrays", new BsonArray
                    {
                        new BsonDocument("$ifNull", new BsonArray { "$Removals", new BsonArray() }),
                        new BsonArray { movement }
                    })
                }
            })
        };

        try
        {
            var changed = await lots.FindOneAndUpdateAsync(filter, Builders<StockLot>.Update.Pipeline(update),
                new FindOneAndUpdateOptions<StockLot> { ReturnDocument = ReturnDocument.After }, cancellationToken);
            if (changed is not null)
            {
                return Results.Ok(changed);
            }

            var rawLots = lots.Database.GetCollection<BsonDocument>(lots.CollectionNamespace.CollectionName);
            var existing = await rawLots.Find(new BsonDocument("_id", lotId)).FirstOrDefaultAsync(cancellationToken);
            if (existing is null)
            {
                return Results.NotFound("Stock lot not found.");
            }

            var lot = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<StockLot>(existing);
            if (existing.TryGetValue("Removals", out var journal))
            {
                var previous = journal.AsBsonArray.Select(entry => entry.AsBsonDocument)
                    .FirstOrDefault(entry => entry["RequestId"].AsString == operationId);
                if (previous is not null)
                {
                    return previous["Quantity"].AsDecimal == request.Quantity
                        ? Results.Ok(lot)
                        : Results.Conflict("This request ID was already used for a different removal.");
                }
            }

            return lot.Unit == "each" && decimal.Truncate(request.Quantity) != request.Quantity
                ? Results.BadRequest("Use a whole number for quantities measured in each.")
                : Results.Conflict("This lot contains less stock than requested. Refresh and try again.");
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Unable to remove stock in MongoDB.");
            return StockUnavailable();
        }
    }

    private static BsonDocument AvailableQuantity() =>
        new("$ifNull", new BsonArray { "$" + nameof(StockLot.RemainingQuantity), "$" + nameof(StockLot.Quantity) });

    private static IResult StockUnavailable() => Results.Problem(statusCode: 503, title: "Stock database unavailable.");
}
