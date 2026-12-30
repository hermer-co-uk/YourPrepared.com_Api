using MongoDB.Driver;
using PrepperApiModels;

internal static class StockEndpoints
{
    public static void MapStockEndpoints(this WebApplication app)
    {
        app.MapPost("/api/stock/lots", ReceiveAsync);
        app.MapGet("/api/stock/lots/{id:guid}", ReadAsync);
    }

    private static async Task<IResult> ReceiveAsync(
        ReceiveStockRequest request, ProductCatalog catalog, IMongoCollection<StockLot> lots,
        ILogger<StockLot> logger, CancellationToken cancellationToken)
    {
        var productId = request.ProductId?.Trim();
        var unit = request.Unit?.Trim().ToLowerInvariant();
        var location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim();

        if (request.RequestId == Guid.Empty || string.IsNullOrEmpty(productId) || request.Quantity <= 0
            || unit is not ("each" or "g" or "kg" or "ml" or "l"))
        {
            return Results.BadRequest("Provide a requestId, productId, positive quantity and a unit of each, g, kg, ml or l.");
        }

        if (unit == "each" && decimal.Truncate(request.Quantity) != request.Quantity)
        {
            return Results.BadRequest("Use a whole number for quantities measured in each.");
        }

        var id = request.RequestId.ToString("D");
        try
        {
            var existing = await FindLotAsync(lots, id, cancellationToken);
            if (existing is not null)
            {
                return Replay(existing, productId, request, unit, location);
            }

            var product = await catalog.FindByIdAsync(productId, cancellationToken);
            if (product?.Id is null)
            {
                return Results.NotFound("Product not found.");
            }

            if (product.Id != productId)
            {
                return Results.BadRequest("Use the id returned by the product endpoint.");
            }

            var lot = new StockLot(id, product.Id, product.Name, request.Quantity, unit, location,
                request.BestBefore, DateTime.UtcNow) { Category = product.Category };
            try
            {
                await lots.InsertOneAsync(lot, cancellationToken: cancellationToken);
                return Results.Created($"/api/stock/lots/{id}", lot);
            }
            catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
            {
                existing = await FindLotAsync(lots, id, cancellationToken);
                return existing is null ? StockUnavailable() : Replay(existing, productId, request, unit, location);
            }
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Unable to record stock in MongoDB.");
            return StockUnavailable();
        }
    }

    private static async Task<IResult> ReadAsync(
        Guid id, IMongoCollection<StockLot> lots, ILogger<StockLot> logger, CancellationToken cancellationToken)
    {
        try
        {
            var lot = await FindLotAsync(lots, id.ToString("D"), cancellationToken);
            return lot is null ? Results.NotFound() : Results.Ok(lot);
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            logger.LogWarning(exception, "Unable to read stock from MongoDB.");
            return StockUnavailable();
        }
    }

    private static Task<StockLot> FindLotAsync(IMongoCollection<StockLot> lots, string id, CancellationToken cancellationToken) =>
        lots.Find(lot => lot.Id == id).FirstOrDefaultAsync(cancellationToken);

    private static IResult Replay(StockLot lot, string productId, ReceiveStockRequest request, string unit, string? location) =>
        lot.ProductId == productId && lot.Quantity == request.Quantity && lot.Unit == unit && lot.Location == location
            && lot.BestBefore == request.BestBefore
            ? Results.Ok(lot)
            : Results.Conflict("This requestId was already used for a different stock intake.");

    private static IResult StockUnavailable() => Results.Problem(statusCode: 503, title: "Stock database unavailable.");
}
