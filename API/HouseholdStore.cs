using MongoDB.Driver;
using PrepperApiModels;

internal sealed class HouseholdStore(IMongoClient mongo, StashIdentityStore stash)
{
    private readonly IMongoCollection<Household> _households =
        mongo.GetDatabase("prepper").GetCollection<Household>("households");

    public async Task<Household?> ReadAsync(CancellationToken cancellationToken)
    {
        var stashId = await stash.ReadAsync(cancellationToken);
        return await _households.Find(value => value.Id == stashId).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Household?> ReadForUserAsync(string userId, CancellationToken cancellationToken)
    {
        var household = await ReadAsync(cancellationToken);
        return household?.Members.Any(member => member.UserId == userId) == true ? household : null;
    }

    public async Task<(Household Household, bool Created)> CreateAsync(
        string ownerId, string name, CancellationToken cancellationToken)
    {
        name = ValidName(name);
        var stashId = await stash.ReadAsync(cancellationToken);
        // The stash ID is also the singleton household's ID. Its unique _id makes creation
        // atomic across API instances, without requiring Mongo replica-set transactions.
        var createdAt = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).UtcDateTime;
        var household = new Household(stashId, name, ownerId, stashId, createdAt,
            [new HouseholdMembership(ownerId, HouseholdRoles.FullControl)]);
        try
        {
            await _households.InsertOneAsync(household, cancellationToken: cancellationToken);
            return (household, true);
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            var existing = (await _households.Find(value => value.Id == stashId).SingleAsync(cancellationToken));
            if (existing.PrimaryAccountHolderId == ownerId && existing.Name == name)
                return (existing, false);
            throw new HouseholdConflictException();
        }
    }

    public async Task<Household?> RenameAsync(string ownerId, string name, CancellationToken cancellationToken)
    {
        name = ValidName(name);
        var stashId = await stash.ReadAsync(cancellationToken);
        return await _households.FindOneAndUpdateAsync(
            value => value.Id == stashId && value.PrimaryAccountHolderId == ownerId,
            Builders<Household>.Update.Set(value => value.Name, name),
            new FindOneAndUpdateOptions<Household> { ReturnDocument = ReturnDocument.After }, cancellationToken);
    }

    public Task LinkPersonAsync(string userId, string householdId, CancellationToken ct) =>
        mongo.GetDatabase("prepper").GetCollection<PersonProfile>("people").UpdateOneAsync(value => value.Id == userId,
            Builders<PersonProfile>.Update.AddToSet(value => value.HouseholdIds, householdId), cancellationToken: ct);

    private static string ValidName(string name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 100)
            throw new ArgumentException("Use a household name of 1–100 characters.");
        return trimmed;
    }
}

internal sealed class HouseholdConflictException() : Exception(
    "A household is already configured. Reload to view it instead of creating another.");

