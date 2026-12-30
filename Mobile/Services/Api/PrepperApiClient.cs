using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using PrepperApiModels;

namespace Prepper;

internal sealed class PrepperApiClient
{
    private static readonly ConcurrentDictionary<string, PrepperApiClient> Clients = new();
    private readonly RemotePrepperApi _remote;
    private readonly PersonalStashStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _retired;
    private bool _online;
    private string? _syncError;

    internal PrepperApiClient(Uri address, PersonalStashStore? store = null, RemotePrepperApi? remote = null, string? sessionId = null)
    {
        _remote = remote ?? new RemotePrepperApi(address);
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(address.AbsoluteUri.TrimEnd('/') + (sessionId is null ? "" : "|" + sessionId))));
        _store = store ?? new PersonalStashStore(Path.Combine(FileSystem.AppDataDirectory, "stashes", key + ".json"));
    }

    public static PrepperApiClient For(Uri address) => Clients.GetOrAdd(address.AbsoluteUri.TrimEnd('/'), _ => new(address));

    public static PrepperApiClient For(DeviceConnection session, AppConnection connections) => Clients.GetOrAdd(
        session.Server + "|" + session.Id, _ => new PrepperApiClient(new Uri(session.Server),
            remote: new RemotePrepperApi(new Uri(session.Server), connections.CreateApiClient(session.Id)), sessionId: session.Id));
    private async Task EnterAsync()
    {
        await _gate.WaitAsync();
        if (_retired) { _gate.Release(); throw new OperationCanceledException("The app connection was reset."); }
    }
    public static async Task RetireAllAsync()
    {
        foreach (var client in Clients.Values.ToArray())
        {
            await client._gate.WaitAsync();
            try { client._retired = true; }
            finally { client._gate.Release(); }
        }
        Clients.Clear();
    }
    public string Status
    {
        get
        {
            var state = _store.Read();
            var pending = state.Pending.Count(change => change.Error is null);
            var issues = state.Pending.Count(change => change.Error is not null);
            var last = state.Snapshot is { } snapshot
                ? $"Last synced {snapshot.FetchedAtUtc.ToLocalTime():g}." : "This phone has no synced copy yet.";
            return $"{(_online ? "Connected." : "Offline copy.")} {last} {pending} changes waiting. {issues} need review."
                + (_syncError is null ? "" : $" {_syncError}");
        }
    }

    public async Task<PendingStashChange[]> IssuesAsync()
    {
        await EnterAsync();
        try { return _store.Read().Pending.Where(change => change.Error is not null).ToArray(); }
        finally { _gate.Release(); }
    }

    public async Task<PersonalSnapshot> ReadLocalAsync()
    {
        await EnterAsync();
        try
        {
            var state = _store.Read();
            return new PersonalSnapshot(state.Snapshot?.StashId ?? "",
                PersonalStashStore.Products(state), PersonalStashStore.Lots(state),
                state.Snapshot?.Removals ?? [], state.Snapshot?.FetchedAtUtc ?? DateTime.MinValue);
        }
        finally { _gate.Release(); }
    }

    public async Task DiscardAsync(Guid id)
    {
        await EnterAsync();
        try
        {
            var state = _store.Read();
            await _store.SaveAsync(state with { Pending = state.Pending.Where(change => change.Id != id).ToArray() });
        }
        finally { _gate.Release(); }
    }

    public async Task SyncAsync()
    {
        await EnterAsync();
        try { await SyncCoreAsync(); }
        finally { _gate.Release(); }
    }

    private async Task SyncCoreAsync()
    {
        try
        {
            var snapshot = await _remote.SnapshotAsync();
            var state = _store.Read();
            if (state.Snapshot is { } previous && previous.StashId != snapshot.StashId)
            {
                _online = false;
                _syncError = "The API is serving a different stash. Local changes were kept for the original stash.";
                return;
            }

            _online = true;
            _syncError = null;
            await AcceptSnapshotAsync(snapshot);
            foreach (var queued in _store.Read().Pending.Where(change => change.Error is null).ToArray())
            {
                try
                {
                    await UploadAsync(queued);
                }
                catch (PrepperApiException exception) when ((int)exception.StatusCode is >= 400 and < 500
                    && exception.StatusCode is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests))
                {
                    state = _store.Read();
                    await _store.SaveAsync(state with
                    {
                        Pending = state.Pending.Select(change => change.Id == queued.Id
                            ? change with { Error = exception.Message } : change).ToArray()
                    });
                }
            }

            await AcceptSnapshotAsync(await _remote.SnapshotAsync());
        }
        catch (Exception exception) when (IsConnectionFailure(exception))
        {
            _online = false;
            _syncError = "Changes are saved on this phone and will sync when the API is available.";
        }
        catch (PrepperApiException exception)
        {
            _online = false;
            _syncError = exception.StatusCode == HttpStatusCode.NotFound
                ? "Update the API to enable stash sync." : exception.Message;
        }
    }

    private async Task AcceptSnapshotAsync(PersonalSnapshot snapshot)
    {
        var state = _store.Read();
        // A previous upload may have committed even if its response never reached this phone.
        var pending = state.Pending.Where(change => !Acknowledged(change, snapshot)).ToArray();
        await _store.SaveAsync(state with { Snapshot = snapshot, Pending = pending });
    }

    private static bool Acknowledged(PendingStashChange change, PersonalSnapshot snapshot)
    {
        if (change.Receipt is { } receipt)
        {
            return snapshot.Lots.Any(lot => lot.Id == receipt.RequestId.ToString("D")
                && lot.ProductId == receipt.ProductId && lot.Quantity == receipt.Quantity
                && lot.Unit == receipt.Unit && lot.Location == receipt.Location && lot.BestBefore == receipt.BestBefore);
        }

        return change.Removal is { } removal && snapshot.Removals.Any(entry =>
            entry.LotId == change.LotId && entry.RequestId == removal.RequestId && entry.Quantity == removal.Quantity);
    }

    private async Task UploadAsync(PendingStashChange change)
    {
        var state = _store.Read();
        var snapshot = state.Snapshot!;
        if (change.Product is { } request)
        {
            Product product;
            try
            {
                product = await _remote.CreateProductAsync(request);
            }
            catch (PrepperApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
            {
                var existing = request.Barcode is { } barcode ? await _remote.LookupAsync(barcode)
                    : await _remote.FindByIdAsync(PersonalStashStore.ProductId(request));
                if (existing is not null && request.Nutrition is { CaloriesPerServing: not null } scannedNutrition)
                    existing = await _remote.SaveNutritionAsync(existing.Id!, scannedNutrition);
                product = existing ?? throw new PrepperApiException(HttpStatusCode.Conflict,
                    "The product could not be matched to the saved item.");
            }

            var oldId = PersonalStashStore.ProductId(request);
            var pending = state.Pending.Where(item => item.Id != change.Id).Select(item =>
                item.Receipt is { } receipt && receipt.ProductId == oldId
                    ? item with { Receipt = receipt with { ProductId = product.Id } } : item).ToArray();
            await _store.SaveAsync(state with
            {
                KnownProducts = UpsertProduct(state.KnownProducts, product),
                Pending = pending
            });
            return;
        }

        StockLot lot;
        if (change.Receipt is { } incoming)
        {
            if (state.Pending.Any(item => item.Product is { } product
                && PersonalStashStore.ProductId(product) == incoming.ProductId))
            {
                throw new PrepperApiException(HttpStatusCode.Conflict, "Resolve the product sync issue before adding this stock.");
            }

            lot = await _remote.ReceiveAsync(incoming);
        }
        else
        {
            lot = await _remote.RemoveAsync(change.LotId!, change.Removal!);
        }

        // Save the server result and remove the operation in the same local commit.
        var removals = snapshot.Removals;
        if (change.Removal is { } removed)
        {
            removals = removals.Append(new StockRemoval(lot.Id, removed.RequestId, removed.Quantity, DateTime.UtcNow)).ToArray();
        }

        await _store.SaveAsync(state with
        {
            Snapshot = snapshot with
            {
                Lots = snapshot.Lots.Where(item => item.Id != lot.Id).Append(lot).ToArray(),
                Removals = removals
            },
            Pending = state.Pending.Where(item => item.Id != change.Id).ToArray()
        });
    }

    public async Task<Product?> LookupAsync(string barcode)
    {
        await EnterAsync();
        try
        {
            var cached = PersonalStashStore.Products(_store.Read()).FirstOrDefault(product =>
                product.Barcode == barcode || product.Id == (barcode.Length == 12 ? "0" + barcode : barcode));
            if (cached is not null) return cached;
            try
            {
                var product = await _remote.LookupAsync(barcode);
                if (product is not null)
                {
                    var state = _store.Read();
                    await _store.SaveAsync(state with { KnownProducts = UpsertProduct(state.KnownProducts, product) });
                }

                return product;
            }
            catch (Exception exception) when (IsConnectionFailure(exception))
            {
                throw new PrepperApiException(HttpStatusCode.ServiceUnavailable,
                    "This product is not saved on the phone yet. Connect to the API to look it up.");
            }
        }
        finally { _gate.Release(); }
    }

    public async Task<Product[]> SearchAsync(string name)
    {
        await SyncAsync();
        await EnterAsync();
        try
        {
            return PersonalStashStore.Products(_store.Read()).Where(product =>
                product.Name?.StartsWith(name, StringComparison.OrdinalIgnoreCase) == true)
                .OrderBy(product => product.Name).ToArray();
        }
        finally { _gate.Release(); }
    }

    public async Task<Product> CreateProductAsync(CreateProductRequest request)
    {
        request = request with
        {
            RequestId = request.RequestId ?? Guid.NewGuid(),
            Name = request.Name?.Trim(), Brands = Clean(request.Brands), Quantity = Clean(request.Quantity),
            Category = Clean(request.Category)
        };
        await EnterAsync();
        try
        {
            var state = _store.Read();
            var id = PersonalStashStore.ProductId(request);
            var existing = PersonalStashStore.Products(state).FirstOrDefault(product => product.Id == id);
            if (existing is not null) return existing;
            await _store.SaveAsync(state with
            {
                Pending = state.Pending.Append(new PendingStashChange(request.RequestId.Value, Product: request)).ToArray()
            });
        }
        finally { _gate.Release(); }

        await SyncAsync();
        await EnterAsync();
        try
        {
            var state = _store.Read();
            ThrowIfRejected(state, request.RequestId.Value);
            return PersonalStashStore.Products(state).First(product => product.Id == PersonalStashStore.ProductId(request));
        }
        finally { _gate.Release(); }
    }

    public async Task<StockLot> ReceiveAsync(ReceiveStockRequest request)
    {
        request = request with { Unit = request.Unit?.Trim().ToLowerInvariant(), Location = Clean(request.Location) };
        if (request.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProductId) || request.Quantity <= 0
            || request.Unit is not ("each" or "g" or "kg" or "ml" or "l")
            || request.Unit == "each" && decimal.Truncate(request.Quantity) != request.Quantity)
        {
            throw new PrepperApiException(HttpStatusCode.BadRequest, "Enter a positive quantity and a valid stock unit.");
        }

        await EnterAsync();
        try
        {
            var state = _store.Read();
            if (!state.Pending.Any(item => item.Id == request.RequestId)
                && (state.Snapshot is null || !Acknowledged(new PendingStashChange(request.RequestId, Receipt: request), state.Snapshot)))
            {
                await _store.SaveAsync(state with
                {
                    Pending = state.Pending.Append(new PendingStashChange(request.RequestId, Receipt: request)).ToArray()
                });
            }
        }
        finally { _gate.Release(); }

        await SyncAsync();
        await EnterAsync();
        try
        {
            var state = _store.Read();
            ThrowIfRejected(state, request.RequestId);
            return PersonalStashStore.Lots(state).First(lot => lot.Id == request.RequestId.ToString("D"));
        }
        finally { _gate.Release(); }
    }

    public async Task<StockLot> RemoveAsync(string id, RemoveStockRequest request)
    {
        if (request.RequestId == Guid.Empty || request.Quantity <= 0)
        {
            throw new PrepperApiException(HttpStatusCode.BadRequest, "Enter a positive quantity to remove.");
        }

        await EnterAsync();
        try
        {
            var state = _store.Read();
            var lot = PersonalStashStore.Lots(state).FirstOrDefault(lot => lot.Id == id)
                ?? throw new PrepperApiException(HttpStatusCode.NotFound, "Stock lot not found on this phone.");
            if (!state.Pending.Any(change => change.Id == request.RequestId)
                && state.Snapshot?.Removals.Any(entry => entry.LotId == id && entry.RequestId == request.RequestId) != true)
            {
                if (request.Quantity > lot.AvailableQuantity)
                {
                    throw new PrepperApiException(HttpStatusCode.Conflict, "There is insufficient stock in this lot.");
                }

                if (lot.Unit == "each" && decimal.Truncate(request.Quantity) != request.Quantity)
                {
                    throw new PrepperApiException(HttpStatusCode.BadRequest, "Use a whole number for counted items.");
                }
                await _store.SaveAsync(state with
                {
                    Pending = state.Pending.Append(new PendingStashChange(request.RequestId, Removal: request, LotId: id)).ToArray()
                });
            }
        }
        finally { _gate.Release(); }

        await SyncAsync();
        await EnterAsync();
        try
        {
            var state = _store.Read();
            ThrowIfRejected(state, request.RequestId);
            return PersonalStashStore.Lots(state).First(lot => lot.Id == id);
        }
        finally { _gate.Release(); }
    }

    public async Task<StockLot[]> ListAsync(string? productId)
    {
        await SyncAsync();
        await EnterAsync();
        try
        {
            return PersonalStashStore.Lots(_store.Read()).Where(lot => lot.AvailableQuantity > 0
                && (productId is null || lot.ProductId == productId)).ToArray();
        }
        finally { _gate.Release(); }
    }

    public Task<LabelProductDraft> IdentifyAsync(FileResult photo) => _remote.IdentifyAsync(photo);
    public Task<BarcodePhotoDraft> IdentifyBarcodeAsync(FileResult photo) => _remote.IdentifyBarcodeAsync(photo);
    public Task<BarcodePhotoDraft> IdentifyBarcodeAsync(byte[] photo) => _remote.IdentifyBarcodeAsync(photo);

    public Task<NutritionLabelDraft> IdentifyNutritionAsync(byte[] photo) => _remote.IdentifyNutritionAsync(photo);
    public async Task<Product> SaveNutritionAsync(string id, Nutrition nutrition)
    {
        await EnterAsync();
        try
        {
            var product = await _remote.SaveNutritionAsync(id, nutrition);
            var state = _store.Read();
            await _store.SaveAsync(state with { KnownProducts = UpsertProduct(state.KnownProducts, product),
                Snapshot = state.Snapshot is { } snapshot ? snapshot with { Products = UpsertProduct(snapshot.Products, product) } : null });
            return product;
        }
        finally { _gate.Release(); }
    }
    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    private static Product[] UpsertProduct(Product[] products, Product product) =>
        products.Where(existing => existing.Id != product.Id).Append(product).ToArray();

    private static void ThrowIfRejected(PersonalStashState state, Guid id)
    {
        if (state.Pending.FirstOrDefault(change => change.Id == id)?.Error is { } error)
            throw new PrepperApiException(HttpStatusCode.Conflict, error);
    }

    private static bool IsConnectionFailure(Exception exception) => exception is HttpRequestException or TaskCanceledException
        || exception is PrepperApiException api && ((int)api.StatusCode >= 500
            || api.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);
}
