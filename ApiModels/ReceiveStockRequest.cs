namespace PrepperApiModels;

public sealed record ReceiveStockRequest(
    Guid RequestId,
    string? ProductId,
    decimal Quantity,
    string? Unit,
    string? Location = null,
    DateOnly? BestBefore = null);
