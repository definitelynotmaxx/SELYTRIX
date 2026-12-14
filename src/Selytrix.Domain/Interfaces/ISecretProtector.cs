namespace Selytrix.Domain.Interfaces;

/// <summary>
/// Protects secrets (API keys) at rest. Implementations encrypt with AES-256-GCM using
/// a master key that is never stored in the database.
/// </summary>
public interface ISecretProtector
{
    /// <summary>Encrypts a UTF-8 secret and returns an opaque, self-contained ciphertext.</summary>
    string Protect(string plaintext);

    /// <summary>Decrypts a value produced by <see cref="Protect"/>. Returns null on tampering or key mismatch.</summary>
    string? Unprotect(string ciphertext);
}

/// <summary>Provides the master key used by <see cref="ISecretProtector"/>.</summary>
public interface IMasterKeyProvider
{
    /// <summary>32 bytes of master key material.</summary>
    byte[] GetMasterKey();

    /// <summary>Human-readable description of where the key comes from (for diagnostics only).</summary>
    string SourceDescription { get; }
}
