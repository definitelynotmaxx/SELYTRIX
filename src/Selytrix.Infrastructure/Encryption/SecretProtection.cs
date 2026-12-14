using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Selytrix.Domain.Interfaces;

namespace Selytrix.Infrastructure.Encryption;

/// <summary>Provides the 256-bit master key for secret encryption.</summary>
/// <remarks>
/// Resolution order:
/// 1. Environment variable <c>SELYTRIX_MASTER_KEY</c> (Base64, 32 bytes) — recommended via Docker secret or .env.
/// 2. File referenced by <c>SELYTRIX_MASTER_KEY_FILE</c> (Docker secret mount), content Base64 or hex.
/// 3. Fallback: generate a random key and persist it to <c>&lt;dataDir&gt;/master.key</c> so restarts keep working.
///    The fallback is logged as a warning: production deployments should use (1) or (2).
/// </remarks>
public sealed class MasterKeyProvider : IMasterKeyProvider
{
    private const int KeyLength = 32;
    private readonly object _lock = new();
    private byte[]? _key;

    public MasterKeyProvider(ILogger<MasterKeyProvider> logger, string dataDirectory)
    {
        _logger = logger;
        _dataDirectory = dataDirectory;
    }

    private readonly ILogger<MasterKeyProvider> _logger;
    private readonly string _dataDirectory;

    public string SourceDescription { get; private set; } = "not loaded";

    public byte[] GetMasterKey()
    {
        lock (_lock)
        {
            _key ??= LoadOrCreateKey();
            return (byte[])_key.Clone();
        }
    }

    private byte[] LoadOrCreateKey()
    {
        var env = Environment.GetEnvironmentVariable("SELYTRIX_MASTER_KEY");
        if (!string.IsNullOrWhiteSpace(env))
        {
            if (TryDecode(env, out var key) && key.Length == KeyLength)
            {
                SourceDescription = "SELYTRIX_MASTER_KEY environment variable";
                return key;
            }
            _logger.LogWarning("SELYTRIX_MASTER_KEY is set but not valid Base64 with 32 bytes; trying other sources.");
        }

        var file = Environment.GetEnvironmentVariable("SELYTRIX_MASTER_KEY_FILE");
        if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
        {
            try
            {
                var content = File.ReadAllText(file).Trim();
                if (TryDecode(content, out var key) && key.Length == KeyLength)
                {
                    SourceDescription = $"key file {file}";
                    return key;
                }
                _logger.LogWarning("Key file {File} does not contain a valid 32-byte Base64 key.", file);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Could not read key file {File}.", file);
            }
        }

        // Fallback for local/desktop-style deployments: persist a random key next to the data.
        var fallbackPath = Path.Combine(_dataDirectory, "master.key");
        if (File.Exists(fallbackPath) && TryDecode(File.ReadAllText(fallbackPath).Trim(), out var existing) && existing.Length == KeyLength)
        {
            SourceDescription = $"fallback key file {fallbackPath}";
            return existing;
        }

        var fresh = RandomNumberGenerator.GetBytes(KeyLength);
        Directory.CreateDirectory(_dataDirectory);
        File.WriteAllText(fallbackPath, Convert.ToBase64String(fresh));
        try
        {
            // Restrict access on Windows (POSIX systems use Docker file modes).
            if (OperatingSystem.IsWindows())
            {
                var security = new System.Security.AccessControl.FileSecurity();
                security.SetAccessRule(new(
                    new System.Security.Principal.NTAccount(Environment.UserName),
                    System.Security.AccessControl.FileSystemRights.Read | System.Security.AccessControl.FileSystemRights.Write,
                    System.Security.AccessControl.AccessControlType.Allow));
                new FileInfo(fallbackPath).SetAccessControl(security);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not restrict permissions of {File}.", fallbackPath);
        }

        _logger.LogWarning(
            "No SELYTRIX_MASTER_KEY configured. Generated a fallback master key at {Path}. " +
            "Set SELYTRIX_MASTER_KEY (Docker secret) in production; changing the key invalidates stored secrets.",
            fallbackPath);
        SourceDescription = $"fallback key file {fallbackPath} (generated)";
        return fresh;
    }

    private static bool TryDecode(string value, out byte[] key)
    {
        key = [];
        value = value.Trim();
        if (value.Length == 0) return false;
        try
        {
            key = Convert.FromBase64String(value);
            return true;
        }
        catch (FormatException)
        {
        }

        // Hex fallback.
        if (value.Length == KeyLength * 2)
        {
            try
            {
                key = Convert.FromHexString(value);
                return true;
            }
            catch (FormatException)
            {
            }
        }
        return false;
    }
}

/// <summary>Encrypts secrets with AES-256-GCM under a master key from <see cref="IMasterKeyProvider"/>.</summary>
/// <remarks>
/// Wire format: ASCII "SELY1" + Base64(payload), payload = [version(1) | nonce(12) | ciphertext+tag].
/// The version byte allows future format changes without breaking stored values.
/// </remarks>
public sealed class AesGcmSecretProtector : ISecretProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const byte FormatVersion = 1;

    private readonly IMasterKeyProvider _masterKeys;

    public AesGcmSecretProtector(IMasterKeyProvider masterKeys) => _masterKeys = masterKeys;

    public string Protect(string plaintext)
    {
        if (plaintext.Length == 0) throw new ArgumentException("Secret must not be empty.", nameof(plaintext));

        var key = _masterKeys.GetMasterKey();
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plaintextBytes = System.Text.Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);
        CryptographicOperations.ZeroMemory(key);

        var payload = new byte[1 + NonceSize + ciphertext.Length + TagSize];
        payload[0] = FormatVersion;
        Buffer.BlockCopy(nonce, 0, payload, 1, NonceSize);
        Buffer.BlockCopy(ciphertext, 0, payload, 1 + NonceSize, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, payload, 1 + NonceSize + ciphertext.Length, TagSize);
        return "SELY1" + Convert.ToBase64String(payload);
    }

    public string? Unprotect(string ciphertext)
    {
        try
        {
            if (ciphertext.Length < 5 || !ciphertext.StartsWith("SELY1", StringComparison.Ordinal)) return null;
            var payload = Convert.FromBase64String(ciphertext[5..]);
            if (payload.Length < 1 + NonceSize + TagSize || payload[0] != FormatVersion) return null;

            var nonce = payload[1..(1 + NonceSize)];
            var tag = payload[^TagSize..];
            var encrypted = payload[(1 + NonceSize)..^TagSize];
            var plaintext = new byte[encrypted.Length];

            var key = _masterKeys.GetMasterKey();
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, encrypted, tag, plaintext);
            CryptographicOperations.ZeroMemory(key);
            return System.Text.Encoding.UTF8.GetString(plaintext);
        }
        catch (CryptographicException)
        {
            return null; // Tampered or wrong key.
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
