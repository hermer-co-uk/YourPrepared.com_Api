using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal sealed class AccountStockReader(HouseholdStore households, IMongoCollection<StockLot> lots)
{
    public async Task<AccountStockPage> ReadAsync(string accountId, string? search, string? location,
        int offset, int limit, CancellationToken ct)
    {
        // This release has one stash per installation. Only members of its household may read it.
        // Never accept an account/household selector from an LLM or an MCP client.
        var household = await households.ReadForUserAsync(accountId, ct)
            ?? throw new UnauthorizedAccessException("Your account has no household stock access.");
        if (offset < 0 || limit is < 1 or > 100 || search?.Length > 100 || location?.Length > 100)
            throw new ArgumentException("Use offset >= 0, limit 1–100, and search/location values up to 100 characters.");
        FilterDefinition<StockLot> filter = new BsonDocument("$expr", new BsonDocument("$gt", new BsonArray {
            new BsonDocument("$ifNull", new BsonArray { "$RemainingQuantity", "$Quantity" }), 0 }));
        if (!string.IsNullOrWhiteSpace(search)) filter &= Builders<StockLot>.Filter.Regex(lot => lot.ProductName,
            new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(search.Trim()), "i"));
        if (!string.IsNullOrWhiteSpace(location)) filter &= Builders<StockLot>.Filter.Eq(lot => lot.Location, location.Trim());
        var page = await lots.Find(filter).SortBy(lot => lot.Id).Skip(offset).Limit(limit + 1).ToListAsync(ct);
        return new AccountStockPage(household.Id, page.Take(limit).Select(lot => new AccountStockItem(
            lot.Id, lot.ProductId, lot.ProductName, lot.AvailableQuantity, lot.Unit, lot.Category, lot.Location, lot.BestBefore)).ToArray(),
            offset, page.Count > limit ? checked(offset + limit) : null);
    }
}