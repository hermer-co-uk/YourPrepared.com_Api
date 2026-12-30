namespace PrepperApiModels;

public sealed record PersonalSnapshot(
    string StashId,
    Product[] Products,
    StockLot[] Lots,
    StockRemoval[] Removals,
    DateTime FetchedAtUtc)
{
    public string? HouseholdId { get; init; }
}

public sealed record StockRemoval(string LotId, Guid RequestId, decimal Quantity, DateTime RemovedAtUtc);

