namespace PrepperApiModels;

public sealed record Product(string? Barcode, string? Name, string? Brands, string? Quantity, Nutrition? Nutrition = null)
{
    public string? Id { get; init; }
    public string? FrontImageUrl { get; init; }
    public string Category { get; init; } = "Uncategorised";
    public string[] CategoryTags { get; init; } = [];
}
