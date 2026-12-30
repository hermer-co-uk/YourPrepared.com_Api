namespace PrepperApiModels;

public sealed record PendingStashChange(
    Guid Id,
    CreateProductRequest? Product = null,
    ReceiveStockRequest? Receipt = null,
    RemoveStockRequest? Removal = null,
    string? LotId = null,
    string? Error = null);

public sealed record PersonalStashState(
    PersonalSnapshot? Snapshot,
    Product[] KnownProducts,
    PendingStashChange[] Pending);
