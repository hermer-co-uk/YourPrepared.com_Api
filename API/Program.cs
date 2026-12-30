using Microsoft.AspNetCore.Http.HttpResults;
using MongoDB.Driver;
using PrepperApiModels;

var builder = WebApplication.CreateBuilder(args);

if (string.IsNullOrWhiteSpace(builder.Configuration["urls"])
    && string.IsNullOrWhiteSpace(builder.Configuration["http_ports"])
    && string.IsNullOrWhiteSpace(builder.Configuration["https_ports"])
    && !builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Any())
{
    builder.WebHost.UseUrls("http://0.0.0.0:5077");
}

var password = builder.Configuration["PrepperMongoPassword"];
if (string.IsNullOrWhiteSpace(password))
{
    throw new InvalidOperationException("Set the PrepperMongoPassword environment variable before starting the API.");
}

var mongoServer = builder.Configuration["Mongo:Host"] ?? "127.0.0.1";
var mongoPort = builder.Configuration.GetValue<int>("Mongo:Port", 27017);

var mongoSettings = new MongoClientSettings
{
    Server = new MongoServerAddress(mongoServer, mongoPort),
    Credential = MongoCredential.CreateCredential("admin", "prepper_admin", password),
    DirectConnection = true,
    ServerSelectionTimeout = TimeSpan.FromSeconds(5)
};

if (!MongoDB.Bson.Serialization.BsonClassMap.IsClassMapRegistered(typeof(Product)))
MongoDB.Bson.Serialization.BsonClassMap.RegisterClassMap<Product>(map =>
{
    map.AutoMap();
    map.MapIdMember(product => product.Id);
    map.MapMember(product => product.Category).SetDefaultValue("Uncategorised");
    map.MapMember(product => product.CategoryTags).SetDefaultValue(Array.Empty<string>());
});
if (!MongoDB.Bson.Serialization.BsonClassMap.IsClassMapRegistered(typeof(StockLot)))
MongoDB.Bson.Serialization.BsonClassMap.RegisterClassMap<StockLot>(map =>
{
    map.AutoMap();
    map.SetIgnoreExtraElements(true);
});
builder.Services.AddHttpClient("labels", client => client.Timeout = TimeSpan.FromSeconds(60)).RemoveAllLoggers();
builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoSettings));
builder.Services.AddSingleton<ProductCatalog>();
builder.Services.AddScoped<ProductNutritionStore>();
builder.Services.AddSingleton<CatalogueStatusService>();
builder.Services.AddSingleton<MapPackStore>();
builder.Services.AddHttpClient("catalogue-download", client => client.Timeout = TimeSpan.FromHours(48)).RemoveAllLoggers();
builder.Services.AddSingleton<CatalogueImportService>();
builder.Services.AddHostedService<PersonProfileMigration>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<CatalogueImportService>());
builder.Services.AddLocalAccounts();
builder.Services.AddStockMcp();
builder.Services.AddHttpClient("llm-test", client => client.Timeout = TimeSpan.FromMinutes(5)).RemoveAllLoggers();
builder.Services.AddSingleton<StashIdentityStore>();
builder.Services.AddSingleton<HouseholdStore>();
builder.Services.AddSingleton<CashPinProtection>();
builder.Services.AddScoped<CashStore>();
builder.Services.AddScoped<InvitationService>();
builder.Services.AddSingleton<ServerConfigurationStore>();
builder.Services.AddSingleton<ILlmSettingsRepository, MongoLlmSettingsRepository>();
builder.Services.AddSingleton<AccountLlmSettingsService>();
builder.Services.AddSingleton<AccountLlmClient>();
builder.Services.AddSingleton<ServerCapabilitiesService>();
builder.Services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>()
    .GetDatabase("prepper").GetCollection<StockLot>("stockLots"));

var app = builder.Build();

#if !DEBUG
app.UseHttpsRedirection();
#endif


app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
#if DEBUG
app.MapDebugResetEndpoints();
#endif
app.MapLocalAccountEndpoints();
app.MapHouseholdEndpoints();
app.MapCashEndpoints();
app.MapBackupEndpoints();
app.MapServerConfigurationEndpoints();
app.MapInvitationEndpoints();
app.MapAccountLlmEndpoints();
app.MapStockMcp();
app.MapGet("/api/products/{barcode}", async (
    string barcode, ProductCatalog catalog, ProductNutritionStore nutritionStore, System.Security.Claims.ClaimsPrincipal user, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    if (!ProductCatalog.IsBarcode(barcode))
    {
        return Results.BadRequest("A barcode must contain only digits.");
    }

    try
    {
        var product = await nutritionStore.ApplyAsync(user, await catalog.FindAsync(barcode, cancellationToken), cancellationToken);
        return product is null ? Results.NotFound() : Results.Ok(product);
    }
    catch (Exception exception) when (exception is MongoException or TimeoutException)
    {
        logger.LogWarning(exception, "Unable to read the product catalog from MongoDB.");
        return CatalogUnavailable();
    }
});

app.MapPost("/api/products", async (
    CreateProductRequest request, ProductCatalog catalog, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    if ((request.Barcode is not null && !ProductCatalog.IsBarcode(request.Barcode)) || string.IsNullOrWhiteSpace(request.Name))
    {
        return Results.BadRequest("Provide a product name and, when available, a barcode containing only digits.");
    }

    if (request.Nutrition is { } nutrition && !IsValidNutrition(nutrition))
    {
        return Results.BadRequest("Use a nutrition basis of serving, 100g or 100ml, non-negative nutrients and a positive servings count when known.");
    }

    try
    {
        var product = await catalog.CreateAsync(request, cancellationToken);
        return product is null
            ? Results.Conflict("A product with this barcode already exists.")
            : Results.Created(product.Barcode is null ? $"/api/products/by-id/{product.Id}" : $"/api/products/{product.Barcode}", product);
    }
    catch (Exception exception) when (exception is MongoException or TimeoutException)
    {
        logger.LogWarning(exception, "Unable to add a product to MongoDB.");
        return CatalogUnavailable();
    }
});

app.MapGet("/api/products/by-id/{id}", async (
    string id, ProductCatalog catalog, ProductNutritionStore nutritionStore, System.Security.Claims.ClaimsPrincipal user, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    try
    {
        var product = await nutritionStore.ApplyAsync(user, await catalog.FindByIdAsync(id, cancellationToken), cancellationToken);
        return product is null ? Results.NotFound() : Results.Ok(product);
    }
    catch (Exception exception) when (exception is MongoException or TimeoutException)
    {
        logger.LogWarning(exception, "Unable to find the product in MongoDB.");
        return CatalogUnavailable();
    }
});

app.MapGet("/api/products", async (
    string? name, ProductCatalog catalog, ILogger<Program> logger, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(name))
    {
        return Results.BadRequest("Provide the beginning of a saved product name.");
    }

    try
    {
        return Results.Ok(await catalog.SearchManualAsync(name.Trim(), cancellationToken));
    }
    catch (Exception exception) when (exception is MongoException or TimeoutException)
    {
        logger.LogWarning(exception, "Unable to search saved products in MongoDB.");
        return CatalogUnavailable();
    }
});

app.MapCatalogueImportEndpoints();
app.MapCapabilitiesEndpoints();
app.MapSyncEndpoints();
app.MapStockEndpoints();
app.MapStockRemovalEndpoints();
app.MapLabelEndpoints();
app.MapProductNutritionEndpoints();
app.MapOfflineMapEndpoints();
app.Run();

static bool IsValidNutrition(Nutrition nutrition)
{
    double?[] values =
    [
        nutrition.EnergyKcal, nutrition.EnergyKj, nutrition.FatGrams, nutrition.SaturatedFatGrams,
        nutrition.CarbohydrateGrams, nutrition.SugarsGrams, nutrition.FiberGrams, nutrition.ProteinGrams,
        nutrition.SaltGrams, nutrition.SodiumGrams, nutrition.CaloriesPerServing, nutrition.ServingsPerItem
    ];
    return (nutrition.Basis is "100g" or "100ml" or "100g/100ml" or "serving")
        && (nutrition.ServingsPerItem is null || nutrition.ServingsPerItem > 0)
        && values.All(value => value is null || (double.IsFinite(value.Value) && value.Value >= 0));
}

static IResult CatalogUnavailable() => Results.Problem(statusCode: 503, title: "Product catalog unavailable.");



public partial class Program { }







