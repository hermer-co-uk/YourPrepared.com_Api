using System.Globalization;
using System.Text.RegularExpressions;
using PrepperApiModels;

namespace Prepper;

internal static partial class FoodEnergy
{
    public static double? Kcal(Product? product, decimal quantity, string unit)
    {
        if (product?.Nutrition is not { } nutrition) return null;
        nutrition = NutritionServing.Enrich(nutrition, product.Quantity);
        if (unit == "each" && nutrition.CaloriesPerServing is { } perServing && nutrition.ServingsPerItem is { } servings)
            return (double)quantity * perServing * servings;
        if (nutrition.Basis == "serving" || nutrition.EnergyKcal is null && nutrition.EnergyKj is null)
        {
            if (nutrition.CaloriesPerServing is not { } calories || NutritionServing.ReadAmount(nutrition.ServingSize, false) is not { } serving) return null;
            var measured = unit switch { "kg" => ((double)quantity * 1000, "g"), "l" => ((double)quantity * 1000, "ml"), _ => ((double)quantity, unit) };
            return measured.Item2 == serving.Unit ? measured.Item1 / serving.Amount * calories : null;
        }
        var energy = nutrition.EnergyKcal ?? nutrition.EnergyKj / 4.184;
        if (energy is null) return null;
        var amount = (double)quantity;
        if (unit == "each")
        {
            var match = ContentQuantity().Match(product.Quantity ?? "");
            if (!match.Success || !double.TryParse(match.Groups[1].Value, NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var content)) return null;
            amount *= content;
            unit = match.Groups[2].Value.ToLowerInvariant();
        }

        if (unit == "kg") { amount *= 1000; unit = "g"; }
        if (unit == "l") { amount *= 1000; unit = "ml"; }
        var compatible = (nutrition.Basis == "100g" && unit == "g")
            || (nutrition.Basis == "100ml" && unit == "ml")
            || (nutrition.Basis == "100g/100ml" && unit is "g" or "ml");
        return compatible ? amount * energy / 100 : null;
    }

    [GeneratedRegex(@"^\s*(\d+(?:\.\d+)?)\s*(kg|g|ml|l)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex ContentQuantity();
}
