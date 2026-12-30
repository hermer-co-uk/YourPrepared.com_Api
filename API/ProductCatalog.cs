using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PrepperApiModels;

internal sealed class ProductCatalog(IMongoClient mongo)
{
    private static readonly ProjectionDefinition<BsonDocument> Projection = Builders<BsonDocument>.Projection
        .Include("code").Include("product_name").Include("brands").Include("quantity").Include("categories_tags")
        .Include("images").Include("lang").Include("lc")
        .Include("serving_size").Include("nutrition.aggregated_set").Include("nutriments").Exclude("_id");

    private readonly IMongoCollection<BsonDocument> _openFoodFacts =
        mongo.GetDatabase("off").GetCollection<BsonDocument>("products");
    private readonly IMongoCollection<Product> _manualProducts =
        mongo.GetDatabase("prepper").GetCollection<Product>("products");

    public static bool IsBarcode(string? barcode) => barcode is { Length: > 0 } && barcode.All(char.IsAsciiDigit);

    public async Task<Product?> FindAsync(string barcode, CancellationToken cancellationToken) =>
        await FindOpenFoodFactsAsync(barcode, cancellationToken)
        ?? await FindManualAsync(CanonicalBarcode(barcode), cancellationToken);

    public Task<Product?> FindByIdAsync(string id, CancellationToken cancellationToken) =>
        IsBarcode(id) ? FindAsync(id, cancellationToken) : FindManualAsync(id, cancellationToken);

    public async Task<Product[]> SearchManualAsync(string name, CancellationToken cancellationToken)
    {
        var filter = Builders<Product>.Filter.Regex(product => product.Name,
            new BsonRegularExpression("^" + Regex.Escape(name), "i"));
        var products = await _manualProducts.Find(filter).SortBy(product => product.Name).ThenBy(product => product.Id)
            .Limit(50).ToListAsync(cancellationToken);
        return products.Select(WithLegacyBarcode).ToArray();
    }

    public async Task<Product?> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var barcode = request.Barcode;
        if (barcode is not null && await FindOpenFoodFactsAsync(barcode, cancellationToken) is not null)
        {
            return null;
        }

        barcode = barcode is null ? null : CanonicalBarcode(barcode);
        var product = new Product(barcode, request.Name!.Trim(), TrimOptional(request.Brands),
            TrimOptional(request.Quantity), request.Nutrition)
        {
            Id = barcode ?? $"manual-{request.RequestId ?? Guid.NewGuid():N}",
            Category = TrimOptional(request.Category) ?? "Uncategorised"
        };

        try
        {
            await _manualProducts.InsertOneAsync(product, cancellationToken: cancellationToken);
            return product;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return null;
        }
    }

    public async Task<Product[]> ReadPersonalProductsAsync(IEnumerable<string> stockProductIds, CancellationToken cancellationToken)
    {
        var manual = await _manualProducts.Find(FilterDefinition<Product>.Empty).ToListAsync(cancellationToken);
        var products = manual.Select(WithLegacyBarcode).ToDictionary(product => product.Id!);
        foreach (var id in stockProductIds.Distinct())
        {
            if (!products.ContainsKey(id) && await FindByIdAsync(id, cancellationToken) is { } product)
            {
                products[id] = product;
            }
        }

        return products.Values.ToArray();
    }

    private async Task<Product?> FindManualAsync(string id, CancellationToken cancellationToken)
    {
        var product = await _manualProducts.Find(product => product.Id == id).FirstOrDefaultAsync(cancellationToken);
        return product is null ? null : WithLegacyBarcode(product);
    }

    private static Product WithLegacyBarcode(Product product) =>
        product.Barcode is null && IsBarcode(product.Id) ? product with { Barcode = product.Id } : product;

    private async Task<Product?> FindOpenFoodFactsAsync(string barcode, CancellationToken cancellationToken)
    {
        var document = await FindExactAsync(barcode, cancellationToken);
        var alternate = barcode.Length switch
        {
            12 => "0" + barcode,
            13 when barcode[0] == '0' => barcode[1..],
            _ => null
        };

        if (document is null && alternate is not null)
        {
            document = await FindExactAsync(alternate, cancellationToken);
        }

        if (document is null)
        {
            return null;
        }

        var code = document["code"].AsString;
        return new Product(code, ReadText(document, "product_name"), ReadText(document, "brands"),
            ReadText(document, "quantity"), ProductNutritionReader.Read(document) is { } nutrition ? NutritionServing.Enrich(nutrition, ReadText(document, "quantity")) : null)
        {
            Id = CanonicalBarcode(code),
            Category = "Food",
            FrontImageUrl = OpenFoodFactsImage.FrontUrl(document, code),
            CategoryTags = document.TryGetValue("categories_tags", out var tags) && tags.IsBsonArray
                ? tags.AsBsonArray.Where(tag => tag.IsString).Select(tag => tag.AsString).ToArray()
                : []
        };
    }

    private Task<BsonDocument> FindExactAsync(string barcode, CancellationToken cancellationToken) =>
        _openFoodFacts.Find(Builders<BsonDocument>.Filter.Eq("code", barcode))
            .Project(Projection).FirstOrDefaultAsync(cancellationToken);

    private static string CanonicalBarcode(string barcode) => barcode.Length == 12 ? "0" + barcode : barcode;

    private static string? TrimOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? ReadText(BsonDocument document, string field) =>
        document.TryGetValue(field, out var value) && value.IsString ? TrimOptional(value.AsString) : null;
}

