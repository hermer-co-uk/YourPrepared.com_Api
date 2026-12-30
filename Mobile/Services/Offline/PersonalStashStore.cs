using System.Text.Json;
using PrepperApiModels;

namespace Prepper;

internal sealed class PersonalStashStore(string path)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private PersonalStashState? _state;

    public PersonalStashState Read()
    {
        return _state ??= File.Exists(path)
            ? JsonSerializer.Deserialize<PersonalStashState>(File.ReadAllText(path), Json)
                ?? throw new IOException("The saved stash could not be read.")
            : new PersonalStashState(null, [], []);
    }

    public async Task SaveAsync(PersonalStashState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write,
            FileShare.None, 4096, FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(output, state, Json);
            output.Flush(flushToDisk: true);
        }
        File.Move(temporary, path, overwrite: true);
        _state = state;
    }

    public static Product[] Products(PersonalStashState state)
    {
        var products = state.KnownProducts.Concat(state.Snapshot?.Products ?? [])
            .Where(product => product.Id is not null).GroupBy(product => product.Id!)
            .ToDictionary(group => group.Key, group => group.Last());
        foreach (var change in state.Pending.Where(change => change.Error is null && change.Product is not null))
        {
            var request = change.Product!;
            var product = new Product(request.Barcode, request.Name, request.Brands, request.Quantity, request.Nutrition)
            {
                Id = ProductId(request),
                Category = string.IsNullOrWhiteSpace(request.Category) ? "Uncategorised" : request.Category.Trim()
            };
            products[product.Id!] = product;
        }

        return products.Values.ToArray();
    }

    public static StockLot[] Lots(PersonalStashState state)
    {
        var lots = (state.Snapshot?.Lots ?? []).ToDictionary(lot => lot.Id);
        var products = Products(state).ToDictionary(product => product.Id!);
        foreach (var change in state.Pending.Where(change => change.Error is null))
        {
            if (change.Receipt is { } receipt)
            {
                var id = receipt.RequestId.ToString("D");
                if (lots.ContainsKey(id))
                {
                    continue;
                }

                products.TryGetValue(receipt.ProductId!, out var product);
                lots[id] = new StockLot(id, receipt.ProductId!, product?.Name, receipt.Quantity,
                    receipt.Unit!, receipt.Location, receipt.BestBefore, DateTime.UtcNow)
                {
                    Category = product?.Category ?? "Uncategorised"
                };
            }

            if (change.Removal is { } removal && lots.TryGetValue(change.LotId!, out var lot))
            {
                if (state.Snapshot?.Removals.Any(entry => entry.LotId == lot.Id && entry.RequestId == removal.RequestId) == true)
                {
                    continue;
                }

                lots[lot.Id] = lot with { RemainingQuantity = Math.Max(0, lot.AvailableQuantity - removal.Quantity) };
            }
        }

        return lots.Values.ToArray();
    }

    public static string ProductId(CreateProductRequest request)
    {
        if (request.Barcode is { } barcode)
        {
            return barcode.Length == 12 ? "0" + barcode : barcode;
        }

        return $"manual-{request.RequestId:N}";
    }
}
