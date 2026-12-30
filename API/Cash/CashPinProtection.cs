using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
internal sealed class CashPinProtection
{
    private readonly PasswordHasher<CashDocument> hasher = new(Options.Create(new PasswordHasherOptions { IterationCount = 600_000 }));
    public static bool Valid(string? pin) => pin is { Length: >= 6 and <= 12 } && pin.All(char.IsAsciiDigit);
    public string Hash(CashDocument stash, string pin)
    {
        if (!Valid(pin)) throw new ArgumentException("Use a PIN of 6–12 digits.");
        return hasher.HashPassword(stash, pin);
    }
    public bool Verify(CashDocument stash, string? pin) => Valid(pin) && stash.PinHash is not null
        && hasher.VerifyHashedPassword(stash, stash.PinHash, pin!) != PasswordVerificationResult.Failed;
}
