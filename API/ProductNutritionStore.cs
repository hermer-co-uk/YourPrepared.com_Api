using System.Security.Claims;
using MongoDB.Driver;
using PrepperApiModels;
internal sealed record HouseholdProductNutrition(string Id, string HouseholdId, string ProductId, Nutrition Nutrition);
internal sealed class ProductNutritionStore(IMongoClient mongo, HouseholdStore households)
{
    private IMongoCollection<HouseholdProductNutrition> Records => mongo.GetDatabase("prepper").GetCollection<HouseholdProductNutrition>("productNutrition");
    public async Task<Product?> ApplyAsync(ClaimsPrincipal user, Product? product, CancellationToken ct)
    {
        if (product?.Id is null || user.FindFirstValue(ClaimTypes.NameIdentifier) is not { } id) return product;
        var household = await households.ReadForUserAsync(id, ct);
        if (household is null) return product;
        var record = await Records.Find(value => value.HouseholdId == household.Id && value.ProductId == product.Id).FirstOrDefaultAsync(ct);
        return record is null ? product : product with { Nutrition = record.Nutrition };
    }
    public async Task<Product[]> ApplyAllAsync(ClaimsPrincipal user, Product[] products, CancellationToken ct)
    {
        if (user.FindFirstValue(ClaimTypes.NameIdentifier) is not { } id) return products;
        var household = await households.ReadForUserAsync(id, ct);
        if (household is null) return products;
        var records = await Records.Find(value => value.HouseholdId == household.Id).ToListAsync(ct);
        var byId = records.ToDictionary(value => value.ProductId, value => value.Nutrition);
        return products.Select(value => byId.TryGetValue(value.Id!, out var nutrition) ? value with { Nutrition = nutrition } : value).ToArray();
    }
    public async Task<Product> SaveAsync(ClaimsPrincipal user, Product product, Nutrition nutrition, CancellationToken ct)
    {
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var household = await households.ReadForUserAsync(userId, ct) ?? throw new UnauthorizedAccessException();
        if (!household.Members.Any(member => member.UserId == userId && member.Role is HouseholdRoles.FullControl or HouseholdRoles.StashConsumer))
            throw new UnauthorizedAccessException();
        double?[] numbers = [nutrition.EnergyKcal, nutrition.EnergyKj, nutrition.FatGrams, nutrition.SaturatedFatGrams,
            nutrition.CarbohydrateGrams, nutrition.SugarsGrams, nutrition.FiberGrams, nutrition.ProteinGrams,
            nutrition.SaltGrams, nutrition.SodiumGrams, nutrition.CaloriesPerServing];
        if (numbers.Any(value => value is { } number && (!double.IsFinite(number) || number < 0)))
            throw new ArgumentException("Nutrient values must be finite and non-negative.");
        var previous = await Records.Find(value => value.HouseholdId == household.Id && value.ProductId == product.Id).FirstOrDefaultAsync(ct);
        var existing = previous?.Nutrition ?? product.Nutrition;
        if (existing is not null && existing.Basis != "serving")
            nutrition = existing with { ServingSize = nutrition.ServingSize ?? existing.ServingSize,
                CaloriesPerServing = nutrition.CaloriesPerServing, ServingsPerItem = nutrition.ServingsPerItem,
                EnergyKcal = nutrition.Basis == existing.Basis ? nutrition.EnergyKcal ?? existing.EnergyKcal : existing.EnergyKcal };
        nutrition = NutritionServing.Enrich(nutrition, product.Quantity);
        if (nutrition.Basis is not ("100g" or "100ml" or "100g/100ml" or "serving") || nutrition.CaloriesPerServing is not >= 0
            || !double.IsFinite(nutrition.CaloriesPerServing.Value) || nutrition.ServingSize?.Length > 200
            || nutrition.ServingsPerItem is { } count && (!double.IsFinite(count) || count <= 0)) throw new ArgumentException("Enter non-negative calories per serving and, when known, a positive number of servings per item.");
        var record = new HouseholdProductNutrition(household.Id + ":" + product.Id, household.Id, product.Id!, nutrition);
        await Records.ReplaceOneAsync(value => value.Id == record.Id, record, new ReplaceOptions { IsUpsert = true }, ct);
        return product with { Nutrition = nutrition };
    }
}
internal static class ProductNutritionEndpoints
{
    public static void MapProductNutritionEndpoints(this WebApplication app) =>
        app.MapPut("/api/products/{id}/nutrition", async (string id, Nutrition nutrition, ClaimsPrincipal user,
            ProductCatalog products, ProductNutritionStore store, CancellationToken ct) =>
        {
            var product = await products.FindByIdAsync(id, ct);
            if (product is null) return Results.NotFound();
            try { return Results.Ok(await store.SaveAsync(user, product, nutrition, ct)); }
            catch (UnauthorizedAccessException) { return Results.Forbid(); }
            catch (ArgumentException error) { return Results.BadRequest(error.Message); }
        }).RequireAuthorization();
}