namespace PrepperApiModels;

public sealed record LabelProductDraft(string? Name, string? Brands, string? Quantity, string? Category, string? Barcode = null);
