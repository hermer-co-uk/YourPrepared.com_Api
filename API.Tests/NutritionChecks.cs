using System.Net;
using System.Net.Http.Json;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;
internal static partial class AccountChecks
{
    private static async Task CheckNutritionAsync(HttpClient owner, HttpClient anonymous, IMongoClient mongo)
    {
        var source = mongo.GetDatabase("off").GetCollection<BsonDocument>("products");
        var before = await source.Find(new BsonDocument("code", "9000000000001")).SingleAsync();
        var nutrition = new Nutrition("serving", "50 g", 150, null, null, null, null, null, null, null, null, null)
            { CaloriesPerServing = 150, ServingsPerItem = 8 };
        Check((await anonymous.PutAsJsonAsync("/api/products/9000000000001/nutrition", nutrition)).StatusCode == HttpStatusCode.Unauthorized,
            "Nutrition updates require an authenticated account.");
        var saved = await owner.PutAsJsonAsync("/api/products/9000000000001/nutrition", nutrition);
        Check(saved.IsSuccessStatusCode && (await saved.Content.ReadFromJsonAsync<Product>())!.Nutrition!.CaloriesPerServing == 150,
            "Household calorie data is stored per serving.");
        var product = (await owner.GetFromJsonAsync<Product>("/api/products/9000000000001"))!;
        Check(product.Nutrition!.ServingsPerItem == 8, "Product lookup returns the household's servings-per-item value.");
        var snapshot = (await owner.GetFromJsonAsync<PersonalSnapshot>("/api/sync"))!;
        // The catalogue fixture is not yet stock; intake makes it available to every household device's snapshot.
        var receipt = await owner.PostAsJsonAsync("/api/stock/lots", new ReceiveStockRequest(Guid.NewGuid(), product.Id, 1, "each", "Kitchen", null));
        receipt.EnsureSuccessStatusCode();
        snapshot = (await owner.GetFromJsonAsync<PersonalSnapshot>("/api/sync"))!;
        Check(snapshot.Products.Any(value => value.Id == product.Id && value.Nutrition?.CaloriesPerServing == 150 && value.Nutrition.ServingsPerItem == 8),
            "Nutrition corrections are included in household offline sync.");
        Check((await anonymous.GetFromJsonAsync<Product>("/api/products/9000000000001"))!.Nutrition is null,
            "Anonymous catalogue lookup does not expose private household nutrition overrides.");
        var after = await source.Find(new BsonDocument("code", "9000000000001")).SingleAsync();
        Check(before.Equals(after), "Saving scanned nutrition leaves the Open Food Facts document unchanged.");
        Check((await owner.PutAsJsonAsync("/api/products/9000000000001/nutrition", nutrition with { ServingsPerItem = 0 })).StatusCode == HttpStatusCode.BadRequest,
            "Nutrition updates reject a zero servings count.");
    }
}
