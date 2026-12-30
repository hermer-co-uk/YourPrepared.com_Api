using System.Text.Json.Serialization;
namespace PrepperApiModels;
public sealed record NutritionLabelDraft(
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] double? CaloriesPerServing,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] double? ServingsPerItem,
    string? ServingSize,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] double? CaloriesPer100g,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] double? CaloriesPer100ml)
{
    public bool IsUsable => new[] { CaloriesPerServing, CaloriesPer100g, CaloriesPer100ml }.Any(value => value is >= 0 && double.IsFinite(value.Value))
        && new[] { CaloriesPerServing, CaloriesPer100g, CaloriesPer100ml }.All(value => value is null || value >= 0 && double.IsFinite(value.Value))
        && (ServingsPerItem is null || ServingsPerItem > 0 && double.IsFinite(ServingsPerItem.Value));
    public Nutrition ToNutrition(string? packageSize)
    {
        var basis = CaloriesPer100g is not null ? "100g" : CaloriesPer100ml is not null ? "100ml" : "serving";
        return NutritionServing.Enrich(new Nutrition(basis, ServingSize, CaloriesPer100g ?? CaloriesPer100ml ?? CaloriesPerServing,
            null, null, null, null, null, null, null, null, null)
            { CaloriesPerServing = CaloriesPerServing, ServingsPerItem = ServingsPerItem }, packageSize);
    }
}