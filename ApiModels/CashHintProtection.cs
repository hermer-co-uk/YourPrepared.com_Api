using System.Security.Cryptography;
using System.Text;
namespace PrepperApiModels;
public sealed record CashHintEnvelope(string Salt, string Nonce, string Ciphertext, string Tag);
// Shared offline format. No PIN/hash is included; authentication of the encrypted hint verifies the PIN.
public static class CashHintProtection
{
    public const int Iterations = 600_000;
    public static CashHintEnvelope Seal(string pin, string hint, string stashId)
    {
        var salt = RandomNumberGenerator.GetBytes(16); var nonce = RandomNumberGenerator.GetBytes(12);
        var key = Rfc2898DeriveBytes.Pbkdf2(pin, salt, Iterations, HashAlgorithmName.SHA256, 32);
        var plain = Encoding.UTF8.GetBytes(hint); var cipher = new byte[plain.Length]; var tag = new byte[16];
        try { using var aes = new AesGcm(key, 16); aes.Encrypt(nonce, plain, cipher, tag, Encoding.UTF8.GetBytes(stashId)); }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(plain); }
        return new(Convert.ToBase64String(salt), Convert.ToBase64String(nonce), Convert.ToBase64String(cipher), Convert.ToBase64String(tag));
    }
    public static string Open(string pin, CashHintEnvelope envelope, string stashId)
    {
        if (pin.Length is < 6 or > 12 || !pin.All(char.IsAsciiDigit)) throw new CryptographicException("Incorrect PIN.");
        byte[] salt, nonce, cipher, tag;
        try { salt = Convert.FromBase64String(envelope.Salt); nonce = Convert.FromBase64String(envelope.Nonce); cipher = Convert.FromBase64String(envelope.Ciphertext); tag = Convert.FromBase64String(envelope.Tag); }
        catch (FormatException) { throw new CryptographicException("Invalid protected hint."); }
        if(salt.Length!=16 || nonce.Length!=12 || tag.Length!=16 || cipher.Length>2000) throw new CryptographicException("Invalid protected hint.");
        var key = Rfc2898DeriveBytes.Pbkdf2(pin, salt, Iterations, HashAlgorithmName.SHA256, 32); var plain = new byte[cipher.Length];
        try { using var aes = new AesGcm(key,16); aes.Decrypt(nonce,cipher,tag,plain,Encoding.UTF8.GetBytes(stashId)); return Encoding.UTF8.GetString(plain); }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(plain); }
    }
}
