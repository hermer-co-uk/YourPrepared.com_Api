namespace PrepperApiModels;

public sealed record Nutrition(
    string Basis,
    string? ServingSize,
    double? EnergyKcal,
    double? EnergyKj,
    double? FatGrams,
    double? SaturatedFatGrams,
    double? CarbohydrateGrams,
    double? SugarsGrams,
    double? FiberGrams,
    double? ProteinGrams,
    double? SaltGrams,
    double? SodiumGrams)
{
    public double? CaloriesPerServing { get; init; }
    public double? ServingsPerItem { get; init; }
}
