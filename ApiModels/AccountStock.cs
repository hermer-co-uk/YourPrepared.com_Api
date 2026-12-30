namespace PrepperApiModels;

public sealed record AccountStockItem(string Id, string ProductId, string? Name, decimal Quantity,
    string Unit, string? Category, string? Location, DateOnly? BestBefore);
public sealed record AccountStockPage(string HouseholdId, AccountStockItem[] Items, int Offset, int? NextOffset);