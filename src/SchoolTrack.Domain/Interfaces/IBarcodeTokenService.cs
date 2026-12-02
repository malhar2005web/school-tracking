namespace SchoolTrack.Domain.Interfaces;

/// <summary>
/// Generates opaque non-sequential student barcode tokens, cryptographic hashes, and encrypted card payloads.
/// </summary>
public interface IBarcodeTokenService
{
    /// <summary>
    /// Generates an opaque, cryptographically random, Code-128-compatible public token (never contains UUIDs).
    /// </summary>
    string GenerateOpaqueToken();

    /// <summary>
    /// Normalizes a scanned token and computes its deterministic SHA-256 hex digest for indexed database lookup.
    /// </summary>
    string HashToken(string rawToken);

    /// <summary>
    /// Encrypts the opaque public token with AES-256-GCM so authorized ID card endpoints can render barcodes dynamically.
    /// </summary>
    string EncryptTokenForCard(string rawToken);

    /// <summary>
    /// Decrypts the stored card payload back into the opaque public token for ID card rendering.
    /// </summary>
    string DecryptTokenForCard(string encryptedToken);

    /// <summary>
    /// Validates whether a scanned string matches expected public barcode token syntax.
    /// </summary>
    bool IsValidTokenFormat(string? rawToken);

    /// <summary>
    /// Returns a redacted preview hint for audit logs (e.g. STK***X9Q).
    /// </summary>
    string GetRedactedHint(string? rawToken);
}
