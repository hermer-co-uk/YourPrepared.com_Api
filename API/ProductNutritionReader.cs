using System.Globalization;
using MongoDB.Bson;
using PrepperApiModels;

internal static class ProductNutritionReader
{
    public static Nutrition? Read(BsonDocument product)
    {
        var aggregate = ReadDocument(ReadDocument(product, "nutrition"), "aggregated_set");
        var nutrients = ReadDocument(aggregate, "nutrients");
        var legacy = ReadDocument(product, "nutriments");

        var servingSize = ReadString(product, "serving_size");
        var aggregateBasis = ReadString(aggregate, "per")
            ?? (ReadNumber(aggregate, "per_quantity") == 100 ? ReadString(aggregate, "per_unit") switch
            {
                "g" => "100g",
                "ml" => "100ml",
                _ => null
            } : null);

        if (aggregateBasis is "100g" or "100ml")
        {
            var current = Build(aggregateBasis, servingSize, key => ReadNumber(ReadDocument(nutrients, key), "value"));
            if (current is not null)
            {
                return current;
            }
        }

        // The legacy suffix covers both mass and volume.
        return Build("100g/100ml", servingSize, key => ReadNumber(legacy, key + "_100g"));
    }

    private static Nutrition? Build(string basis, string? servingSize, Func<string, double?> read)
    {
        var values = new Nutrition(
            basis, servingSize,
            read("energy-kcal"), read("energy-kj") ?? read("energy"),
            read("fat"), read("saturated-fat"), read("carbohydrates"), read("sugars"),
            read("fiber"), read("proteins"), read("salt"), read("sodium"));

        return values is
        {
            EnergyKcal: null, EnergyKj: null, FatGrams: null, SaturatedFatGrams: null,
            CarbohydrateGrams: null, SugarsGrams: null, FiberGrams: null,
            ProteinGrams: null, SaltGrams: null, SodiumGrams: null
        } ? null : values;
    }

    private static BsonDocument? ReadDocument(BsonDocument? document, string key) =>
        document is not null && document.TryGetValue(key, out var value) && value.IsBsonDocument
            ? value.AsBsonDocument : null;

    private static string? ReadString(BsonDocument? document, string key) =>
        document is not null && document.TryGetValue(key, out var value) && value.IsString
            && !string.IsNullOrWhiteSpace(value.AsString)
            ? value.AsString : null;

    private static double? ReadNumber(BsonDocument? document, string key)
    {
        if (document is null || !document.TryGetValue(key, out var value))
        {
            return null;
        }

        var number = value.IsNumeric ? value.ToDouble()
            : value.IsString && double.TryParse(value.AsString, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? parsed : double.NaN;

        return double.IsFinite(number) && number >= 0 ? number : null;
    }
}
