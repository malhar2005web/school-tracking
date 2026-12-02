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
    private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Prefix = "STK";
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
        Span<byte> randomBytes = stackalloc byte[13];
        RandomNumberGenerator.Fill(randomBytes);
        Span<char> chars = stackalloc char[Prefix.Length + 13];
        Prefix.AsSpan().CopyTo(chars);

        for (int i = 0; i < 13; i++)
        {
            chars[Prefix.Length + i] = Alphabet[randomBytes[i] % Alphabet.Length];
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
