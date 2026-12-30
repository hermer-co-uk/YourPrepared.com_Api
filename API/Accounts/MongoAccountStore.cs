using Microsoft.AspNetCore.Identity;
using MongoDB.Driver;

internal sealed class MongoAccountStore(IMongoClient mongo) :
    IUserPasswordStore<LocalUser>, IUserSecurityStampStore<LocalUser>, IUserLockoutStore<LocalUser>
{
    private readonly IMongoCollection<LocalUser> _users = mongo.GetDatabase("prepper").GetCollection<LocalUser>("users");

    public Task<bool> AdministratorExistsAsync(CancellationToken cancellationToken) =>
        _users.Find(user => user.Id == LocalUser.AdministratorId).AnyAsync(cancellationToken);

    public async Task<IdentityResult> CreateAsync(LocalUser user, CancellationToken cancellationToken)
    {
        await _users.Indexes.CreateOneAsync(new CreateIndexModel<LocalUser>(
            Builders<LocalUser>.IndexKeys.Ascending(value => value.NormalizedUserName),
            new CreateIndexOptions { Unique = true, Name = "unique_user_name" }), cancellationToken: cancellationToken);
        try
        {
            await _users.InsertOneAsync(user, cancellationToken: cancellationToken);
            return IdentityResult.Success;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return IdentityResult.Failed(new IdentityError { Code = "AccountExists", Description = "An account already exists. Sign in instead." });
        }
    }

    public async Task<IdentityResult> UpdateAsync(LocalUser user, CancellationToken cancellationToken)
    {
        var previous = user.ConcurrencyStamp;
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        var result = await _users.ReplaceOneAsync(
            value => value.Id == user.Id && value.ConcurrencyStamp == previous, user, cancellationToken: cancellationToken);
        return result.MatchedCount == 1 ? IdentityResult.Success : IdentityResult.Failed(new IdentityErrorDescriber().ConcurrencyFailure());
    }

    public Task<IdentityResult> DeleteAsync(LocalUser user, CancellationToken cancellationToken) =>
        Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "DeleteUnavailable", Description = "Account deletion is not available." }));

    public Task<LocalUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        _users.Find(user => user.Id == userId).FirstOrDefaultAsync(cancellationToken)!;
    public Task<LocalUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        _users.Find(user => user.NormalizedUserName == normalizedUserName).FirstOrDefaultAsync(cancellationToken)!;

    public async Task<bool> RecoverAsync(LocalUser user, string codeHash, string passwordHash, CancellationToken cancellationToken)
    {
        // Consuming a code and replacing the credentials is one operation, including across API instances.
        var filter = Builders<LocalUser>.Filter.Eq(value => value.Id, user.Id)
            & Builders<LocalUser>.Filter.AnyEq(value => value.RecoveryCodeHashes, codeHash);
        var update = Builders<LocalUser>.Update
            .Set(value => value.PasswordHash, passwordHash)
            .Set(value => value.SecurityStamp, Guid.NewGuid().ToString())
            .Set(value => value.ConcurrencyStamp, Guid.NewGuid().ToString())
            .Set(value => value.AccessFailedCount, 0)
            .Set(value => value.LockoutEnd, null)
            .Pull(value => value.RecoveryCodeHashes, codeHash);
        return (await _users.UpdateOneAsync(filter, update, cancellationToken: cancellationToken)).MatchedCount == 1;
    }

    public Task<string> GetUserIdAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.Id);
    public Task<string?> GetUserNameAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.UserName);
    public Task SetUserNameAsync(LocalUser user, string? name, CancellationToken cancellationToken) { user.UserName = name; return Task.CompletedTask; }
    public Task<string?> GetNormalizedUserNameAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.NormalizedUserName);
    public Task SetNormalizedUserNameAsync(LocalUser user, string? name, CancellationToken cancellationToken) { user.NormalizedUserName = name; return Task.CompletedTask; }
    public Task SetPasswordHashAsync(LocalUser user, string? hash, CancellationToken cancellationToken) { user.PasswordHash = hash; return Task.CompletedTask; }
    public Task<string?> GetPasswordHashAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.PasswordHash);
    public Task<bool> HasPasswordAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.PasswordHash is not null);
    public Task SetSecurityStampAsync(LocalUser user, string stamp, CancellationToken cancellationToken) { user.SecurityStamp = stamp; return Task.CompletedTask; }
    public Task<string?> GetSecurityStampAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.SecurityStamp);
    public Task<DateTimeOffset?> GetLockoutEndDateAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.LockoutEnd);
    public Task SetLockoutEndDateAsync(LocalUser user, DateTimeOffset? end, CancellationToken cancellationToken) { user.LockoutEnd = end; return Task.CompletedTask; }
    public Task<int> IncrementAccessFailedCountAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(++user.AccessFailedCount);
    public Task ResetAccessFailedCountAsync(LocalUser user, CancellationToken cancellationToken) { user.AccessFailedCount = 0; return Task.CompletedTask; }
    public Task<int> GetAccessFailedCountAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.AccessFailedCount);
    public Task<bool> GetLockoutEnabledAsync(LocalUser user, CancellationToken cancellationToken) => Task.FromResult(user.LockoutEnabled);
    public Task SetLockoutEnabledAsync(LocalUser user, bool enabled, CancellationToken cancellationToken) { user.LockoutEnabled = enabled; return Task.CompletedTask; }
    public void Dispose() { }
}
