using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using MongoDB.Driver;
using PrepperApiModels;
internal sealed class CashDocument
{
    public string Id { get; set; } = "";
    public string HouseholdId { get; set; } = "";
    public string Currency { get; set; } = "";
    public decimal InitialAmount { get; set; }
    public decimal Balance { get; set; }
    public string ProtectedHint { get; set; } = "";
    public string? PinHash { get; set; }
    public CashHintEnvelope? OfflineHint { get; set; }
    public int FailedPinAttempts { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public CashAdjustment[] Adjustments { get; set; } = [];
}
internal sealed record CashAdjustment(string RequestId, decimal Change);
internal sealed record CashLocationAccess(string Id, string HouseholdId, string UserId, bool Allowed);
internal sealed class CashStore(IMongoClient mongo, HouseholdStore households, IDataProtectionProvider protection, CashPinProtection pins)
{
    private IMongoCollection<CashDocument> Stashes => mongo.GetDatabase("prepper").GetCollection<CashDocument>("cashStashes");
    private IMongoCollection<CashLocationAccess> Access => mongo.GetDatabase("prepper").GetCollection<CashLocationAccess>("cashLocationAccess");
    private IDataProtector Protector => protection.CreateProtector("YourPrepared.Cash.LocationHint.v1");
    private async Task<(Household Household, string User, bool View, bool Manage, bool Owner)> Scope(ClaimsPrincipal user, CancellationToken ct)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
        var house = await households.ReadForUserAsync(id, ct) ?? throw new UnauthorizedAccessException();
        var owner = house.PrimaryAccountHolderId == id;
        var access = owner || await Access.Find(v => v.HouseholdId == house.Id && v.UserId == id && v.Allowed).AnyAsync(ct);
        var manage = access && (owner || house.Members.Any(m => m.UserId == id && m.Role == HouseholdRoles.FullControl));
        return (house, id, access, manage, owner);
    }
    private static CashStashSummary Summary(CashDocument value) => new(value.Id, value.Currency, value.Balance, value.PinHash is not null, value.OfflineHint);
    public async Task<CashOverview> Read(ClaimsPrincipal user, CancellationToken ct)
    {
        var scope = await Scope(user, ct);
        var values = await Stashes.Find(v => v.HouseholdId == scope.Household.Id).ToListAsync(ct);
        return new(values.GroupBy(v => v.Currency).OrderBy(g => g.Key).Select(g => new CashTotal(g.Key, g.Sum(v => v.Balance))).ToArray(),
            scope.View ? values.Select(Summary).ToArray() : [], scope.View, scope.Manage, scope.Owner);
    }
    public async Task<CashStashSummary> Create(ClaimsPrincipal user, CreateCashStashRequest request, CancellationToken ct)
    {
        var scope = await Scope(user, ct);
        if (!scope.Manage) throw new UnauthorizedAccessException();
        var currency = request.Currency?.Trim().ToUpperInvariant() ?? "";
        if (request.RequestId == Guid.Empty || currency.Length != 3 || !currency.All(c => c is >= 'A' and <= 'Z')
            || !ValidAmount(request.Amount) || request.Amount <= 0 || string.IsNullOrWhiteSpace(request.Hint) || request.Hint.Length > 500)
            throw new ArgumentException("Enter a positive cash amount (up to two decimals), a three-letter currency and a location hint of 1–500 characters.");
        if (request.Pin is not null && !CashPinProtection.Valid(request.Pin)) throw new ArgumentException("Use a PIN of 6–12 digits or leave protection off.");
        var value = new CashDocument
        {
            Id = scope.Household.Id + ":" + request.RequestId.ToString("N"),
            HouseholdId = scope.Household.Id,
            Currency = currency,
            Balance = request.Amount,
            InitialAmount = request.Amount,
            ProtectedHint = Protector.Protect(request.Hint.Trim())
        };
        if (request.Pin is not null) { value.PinHash = pins.Hash(value, request.Pin); value.OfflineHint = CashHintProtection.Seal(request.Pin, request.Hint.Trim(), value.Id); value.ProtectedHint = ""; }
        try { await Stashes.InsertOneAsync(value, cancellationToken: ct); }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            var existing = await Find(scope.Household.Id, value.Id, ct);
            if (existing.Currency != currency || existing.InitialAmount != request.Amount || (existing.PinHash is null ? request.Pin is not null : !pins.Verify(existing, request.Pin)) || ReadHint(existing, request.Pin) != request.Hint.Trim())
                throw new CashConflictException("That request was already used for different cash details.");
            value = existing;
        }
        return Summary(value);
    }
    private static bool ValidAmount(decimal value) => value >= -1_000_000_000_000m && value <= 1_000_000_000_000m && decimal.Round(value, 2) == value;
    private async Task<CashDocument> Find(string household, string id, CancellationToken ct) =>
        await Stashes.Find(v => v.HouseholdId == household && v.Id == id).FirstOrDefaultAsync(ct) ?? throw new KeyNotFoundException();
    public async Task<CashStashSummary> Adjust(ClaimsPrincipal user, string id, AdjustCashRequest request, CancellationToken ct)
    {
        var scope = await Scope(user, ct);
        if (!scope.Manage) throw new UnauthorizedAccessException();
        if (request.RequestId == Guid.Empty || request.Change == 0 || !ValidAmount(request.Change)) throw new ArgumentException("Enter a non-zero cash change with up to two decimals.");
        var key = request.RequestId.ToString("N");
        var filter = Builders<CashDocument>.Filter.Where(v => v.HouseholdId == scope.Household.Id && v.Id == id)
            & Builders<CashDocument>.Filter.Not(Builders<CashDocument>.Filter.ElemMatch(v => v.Adjustments, v => v.RequestId == key))
            & Builders<CashDocument>.Filter.Gte(v => v.Balance, request.Change < 0 ? -request.Change : 0)
            & Builders<CashDocument>.Filter.Lte(v => v.Balance, request.Change > 0 ? 1_000_000_000_000m - request.Change : 1_000_000_000_000m);
        var updated = await Stashes.FindOneAndUpdateAsync(filter, Builders<CashDocument>.Update.Inc(v => v.Balance, request.Change)
            .Push(v => v.Adjustments, new CashAdjustment(key, request.Change)), new() { ReturnDocument = ReturnDocument.After }, ct);
        if (updated is not null) return Summary(updated);
        var current = await Find(scope.Household.Id, id, ct);
        var previous = current.Adjustments.FirstOrDefault(v => v.RequestId == key);
        if (previous is not null && previous.Change == request.Change) return Summary(current);
        throw new CashConflictException(previous is not null ? "That request was already used for a different amount." : "The change exceeds the available balance or supported total.");
    }
    public async Task<CashLocationHint> Reveal(ClaimsPrincipal user, string id, RevealCashHintRequest request, CancellationToken ct)
    {
        var scope = await Scope(user, ct);
        if (!scope.View) throw new UnauthorizedAccessException(); // PIN alone never grants location permission.
        var value = await Find(scope.Household.Id, id, ct);
        if (value.PinHash is not null)
        {
            if (value.LockedUntilUtc > DateTime.UtcNow) throw new CashLockedException();
            if (value.LockedUntilUtc is not null)
                await Stashes.UpdateOneAsync(v => v.Id == id && v.LockedUntilUtc == value.LockedUntilUtc,
                    Builders<CashDocument>.Update.Set(v => v.FailedPinAttempts, 0).Set(v => v.LockedUntilUtc, null), cancellationToken: ct);
            if (!pins.Verify(value, request.Pin))
            {
                var failed = await Stashes.FindOneAndUpdateAsync(v => v.Id == id && v.HouseholdId == scope.Household.Id,
                    Builders<CashDocument>.Update.Inc(v => v.FailedPinAttempts, 1), new() { ReturnDocument = ReturnDocument.After }, ct);
                if (failed.FailedPinAttempts >= 5) await Stashes.UpdateOneAsync(v => v.Id == id,
                    Builders<CashDocument>.Update.Set(v => v.LockedUntilUtc, DateTime.UtcNow.AddMinutes(5)), cancellationToken: ct);
                throw new UnauthorizedAccessException();
            }
            await Stashes.UpdateOneAsync(v => v.Id == id, Builders<CashDocument>.Update.Set(v => v.FailedPinAttempts, 0).Set(v => v.LockedUntilUtc, null), cancellationToken: ct);
        }
        return new(ReadHint(value, request.Pin));
    }
    private string ReadHint(CashDocument value, string? pin) => value.PinHash is null ? Protector.Unprotect(value.ProtectedHint) : CashHintProtection.Open(pin ?? "", value.OfflineHint ?? throw new IOException("The protected hint is unavailable."), value.Id);
    public async Task<CashAccessMember[]> Members(ClaimsPrincipal user, CancellationToken ct)
    {
        var scope = await Scope(user, ct);
        if (!scope.Owner) throw new UnauthorizedAccessException();
        var grants = await Access.Find(v => v.HouseholdId == scope.Household.Id && v.Allowed).ToListAsync(ct);
        var memberIds = scope.Household.Members.Select(m => m.UserId).ToArray();
        var people = await mongo.GetDatabase("prepper").GetCollection<PersonProfile>("people").Find(v => memberIds.Contains(v.Id)).ToListAsync(ct);
        return scope.Household.Members.Select(m => new CashAccessMember(m.UserId, people.FirstOrDefault(p => p.Id == m.UserId)?.Nickname
            ?? people.FirstOrDefault(p => p.Id == m.UserId)?.Name ?? (m.UserId == scope.User ? "Household owner" : "Member"),
            m.UserId == scope.User || grants.Any(g => g.UserId == m.UserId), m.UserId == scope.User)).ToArray();
    }
    public async Task Grant(ClaimsPrincipal user, string userId, CashAccessRequest request, CancellationToken ct)
    {
        var scope = await Scope(user, ct);
        if (!scope.Owner) throw new UnauthorizedAccessException();
        if (scope.User == userId || !scope.Household.Members.Any(m => m.UserId == userId)) throw new ArgumentException("Choose another member of this household.");
        var value = new CashLocationAccess(scope.Household.Id + ":" + userId, scope.Household.Id, userId, request.CanViewCashLocations);
        await Access.ReplaceOneAsync(v => v.Id == value.Id, value, new ReplaceOptions { IsUpsert = true }, ct);
    }
}
internal sealed class CashConflictException(string message) : Exception(message);
internal sealed class CashLockedException : Exception;



