using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using PrepperApiModels;

internal sealed class LocalAccountService(UserManager<LocalUser> users, MongoAccountStore store)
{
    public async Task<(IdentityResult Result, LocalUser? User, string[] Codes)> CreateAdministratorAsync(
        CreateAdministratorRequest request, CancellationToken cancellationToken)
    {
        var name = request.UserName.Trim();
        if (name.Length is < 3 or > 64)
            return (IdentityResult.Failed(new IdentityError { Description = "Use a username of 3–64 characters." }), null, []);
        if (await store.AdministratorExistsAsync(cancellationToken))
            return (IdentityResult.Failed(new IdentityError { Description = "The administrator already exists. Sign in instead." }), null, []);
        var codes = GenerateCodes();
        var user = new LocalUser
        {
            Id = LocalUser.AdministratorId, UserName = name,
            IsServerAdministrator = true, LockoutEnabled = true,
            RecoveryCodeHashes = codes.Select(HashCode).ToArray()
        };
        var result = await users.CreateAsync(user, request.Password);
        return result.Succeeded ? (result, user, codes) : (result, null, []);
    }

    public async Task<IdentityResult> RecoverAsync(RecoverAccountRequest request, CancellationToken cancellationToken)
    {
        var user = await users.FindByNameAsync(request.UserName.Trim());
        var hash = HashCode(request.RecoveryCode);
        if (user is null || !user.RecoveryCodeHashes.Contains(hash))
            return InvalidRecovery();
        foreach (var validator in users.PasswordValidators)
        {
            var validation = await validator.ValidateAsync(users, user, request.NewPassword);
            if (!validation.Succeeded) return validation;
        }
        var recovered = await store.RecoverAsync(user, hash,
            users.PasswordHasher.HashPassword(user, request.NewPassword), cancellationToken);
        return recovered ? IdentityResult.Success : InvalidRecovery();
    }

    public async Task<(IdentityResult Result, string[] Codes)> ReplaceRecoveryCodesAsync(LocalUser user)
    {
        var codes = GenerateCodes();
        user.RecoveryCodeHashes = codes.Select(HashCode).ToArray();
        var result = await users.UpdateAsync(user);
        return (result, result.Succeeded ? codes : []);
    }

    private static IdentityResult InvalidRecovery() => IdentityResult.Failed(new IdentityError
    {
        Description = "The username or recovery code is incorrect, or the code has already been used."
    });
    private static string[] GenerateCodes() => Enumerable.Range(0, 10).Select(_ =>
    {
        var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        return string.Join("-", Enumerable.Range(0, 4).Select(index => raw.Substring(index * 8, 8)));
    }).ToArray();
    private static string HashCode(string code) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(code.Trim().Replace("-", "").Replace(" ", "").ToUpperInvariant())));
}

