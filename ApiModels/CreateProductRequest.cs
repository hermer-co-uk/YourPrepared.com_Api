namespace PrepperApiModels;

public sealed record CreateProductRequest(
    string? Barcode,
    string? Name,
    string? Brands = null,
    string? Quantity = null,
    Nutrition? Nutrition = null,
    string? Category = null, Guid? RequestId = null);

