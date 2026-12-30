namespace PrepperApiModels;

public sealed record StockLot(
    string Id,
    string ProductId,
    string? ProductName,
    decimal Quantity,
    string Unit,
    string? Location,
    DateOnly? BestBefore,
    DateTime ReceivedAtUtc)
{
    public string? Category { get; init; }
    public decimal? RemainingQuantity { get; init; }
    public decimal AvailableQuantity => RemainingQuantity ?? Quantity;
}
