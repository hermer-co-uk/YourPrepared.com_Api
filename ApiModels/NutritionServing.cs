using System.Globalization;
using System.Text.RegularExpressions;
namespace PrepperApiModels;
public static partial class NutritionServing
{
    public static Nutrition Enrich(Nutrition value, string? packageSize)
    {
        var serving = ReadAmount(value.ServingSize, false);
        var package = ReadAmount(packageSize, true);
        var calories = value.CaloriesPerServing ?? (value.Basis == "serving" ? value.EnergyKcal ?? value.EnergyKj / 4.184 : null);
        var energy = value.EnergyKcal ?? value.EnergyKj / 4.184;
        if (calories is null && serving is { } size && energy is { } kcal
            && (value.Basis == "100g/100ml" || value.Basis == "100" + size.Unit)) calories = kcal * size.Amount / 100;
        var servings = value.ServingsPerItem;
        if (servings is null && serving is { } portion && package is { } pack && portion.Unit == pack.Unit)
            servings = pack.Amount / portion.Amount;
        return value with { CaloriesPerServing = calories, ServingsPerItem = servings };
    }
    public static (double Amount, string Unit)? ReadAmount(string? text, bool package)
    {
        var match = PackageAmount().Match(text ?? "");
        if (!match.Success && !package) match = ServingAmount().Match(text ?? "");
        if (!match.Success || !double.TryParse(match.Groups["amount"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var amount) || !double.IsFinite(amount) || amount <= 0) return null;
        if (match.Groups["count"].Success && double.TryParse(match.Groups["count"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var count)) amount *= count;
        if (!double.IsFinite(amount) || amount <= 0) return null;
        var unit = match.Groups["unit"].Value.ToLowerInvariant();
        if (unit == "kg") { amount *= 1000; unit = "g"; }
        if (unit == "l") { amount *= 1000; unit = "ml"; }
        return (amount, unit);
    }
    [GeneratedRegex(@"^\s*(?:(?<count>\d+)\s*[x×]\s*)?(?<amount>\d+(?:[.,]\d+)?)\s*(?<unit>kg|g|ml|l)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex PackageAmount();
    [GeneratedRegex(@"(?<![\d.,])(?<amount>\d+(?:[.,]\d+)?)\s*(?<unit>kg|ml|g|l)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ServingAmount();
}