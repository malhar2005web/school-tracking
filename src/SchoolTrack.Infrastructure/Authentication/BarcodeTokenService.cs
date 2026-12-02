using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SchoolTrack.Domain.Interfaces;

namespace SchoolTrack.Infrastructure.Authentication;

/// <summary>
/// Cryptographic barcode token service using CSPRNG token issuance, SHA-256 lookup digests, and AES-256-GCM.
/// </summary>
public sealed class BarcodeTokenService : IBarcodeTokenService
{
    private readonly byte[] _encryptionKey;

    public BarcodeTokenService(IOptions<JwtSettings> jwtOptions)
    {
        var secret = jwtOptions.Value.SecretKey;
        if (string.IsNullOrWhiteSpace(secret))
        {
            secret = "SchoolTrack_DefaultSecretKey_MustBeOverriddenInProductionEnvironments12345!";
        }
        _encryptionKey = SHA256.HashData(Encoding.UTF8.GetBytes($"BarcodeCardKey::{secret}"));
    }

    public string GenerateOpaqueToken()
    {
        // Generate a cryptographically random, non-sequential 10-digit numeric token.
        // Encodes in double-density Code 128 Set C (only ~90 modules vs ~209 modules),
        // making bars ~2.3x thicker for fast, long-range scanning on compact student ID cards.
        Span<char> chars = stackalloc char[10];
        chars[0] = (char)('1' + RandomNumberGenerator.GetInt32(9));
        for (int i = 1; i < 10; i++)
        {
            chars[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));
        }

        return new string(chars);
    }

    public string HashToken(string rawToken)
    {
        var normalized = rawToken.Trim().ToUpperInvariant();
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexStringLower(bytes);
    }

    public string EncryptTokenForCard(string rawToken)
    {
        var normalized = rawToken.Trim().ToUpperInvariant();
        var plaintext = Encoding.UTF8.GetBytes(normalized);
        var nonce = new byte[12];
        RandomNumberGenerator.Fill(nonce);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(_encryptionKey, 16);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        var combined = new byte[12 + 16 + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, 12);
        Buffer.BlockCopy(tag, 0, combined, 12, 16);
        Buffer.BlockCopy(ciphertext, 0, combined, 28, ciphertext.Length);
        return Convert.ToBase64String(combined);
    }

    public string DecryptTokenForCard(string encryptedToken)
    {
        var combined = Convert.FromBase64String(encryptedToken);
        if (combined.Length <= 28)
            throw new CryptographicException("Invalid encrypted barcode token payload.");

        var nonce = combined.AsSpan(0, 12);
        var tag = combined.AsSpan(12, 16);
        var ciphertext = combined.AsSpan(28);
        var plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(_encryptionKey, 16);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        return Encoding.UTF8.GetString(plaintext);
    }

    public bool IsValidTokenFormat(string? rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken)) return false;
        var trimmed = rawToken.Trim();
        if (trimmed.Length < 10 || trimmed.Length > 32) return false;

        // Reject raw UUIDs explicitly
        if (Guid.TryParse(trimmed, out _)) return false;

        foreach (var ch in trimmed)
        {
            if (!(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_'))
                return false;
        }
        return true;
    }

    public string GetRedactedHint(string? rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken)) return "EMPTY";
        var trimmed = rawToken.Trim();
        if (trimmed.Length <= 6) return "***";
        return $"{trimmed[..3]}***{trimmed[^3..]}";
    }
}
