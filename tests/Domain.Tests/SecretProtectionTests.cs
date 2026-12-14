using Microsoft.Extensions.Logging.Abstractions;
using Selytrix.Infrastructure.Encryption;
using Xunit;

namespace Domain.Tests;

/// <summary>Secret-at-rest encryption tests: AES-256-GCM with an external master key (PART 13, 14).</summary>
public class SecretProtectionTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "selytrix-tests-" + Guid.NewGuid().ToString("N"));

    public SecretProtectionTests() => Directory.CreateDirectory(_tempDir);

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch (IOException) { }
    }

    private static MasterKeyProvider ProviderWithEnv(string tempDir, string keyBase64)
    {
        Environment.SetEnvironmentVariable("SELYTRIX_MASTER_KEY", keyBase64);
        try
        {
            var provider = new MasterKeyProvider(NullLogger<MasterKeyProvider>.Instance, tempDir);
            _ = provider.GetMasterKey(); // load eagerly while the env var is set
            return provider;
        }
        finally
        {
            Environment.SetEnvironmentVariable("SELYTRIX_MASTER_KEY", null);
        }
    }

    [Fact]
    public void ProtectAndUnprotect_RoundTrips()
    {
        var key = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
        var protector = new AesGcmSecretProtector(ProviderWithEnv(_tempDir, key));

        const string secret = "node64_0123456789abcdefSECRET";
        var protectedValue = protector.Protect(secret);

        Assert.NotEqual(secret, protectedValue);
        Assert.StartsWith("SELY1", protectedValue);
        Assert.Equal(secret, protector.Unprotect(protectedValue));
    }

    [Fact]
    public void Ciphertext_DoesNotContainPlaintext()
    {
        var key = Convert.ToBase64String(new byte[32]);
        var protector = new AesGcmSecretProtector(ProviderWithEnv(_tempDir, key));

        var protectedValue = protector.Protect("node64_MyTopSecretKey42");

        Assert.DoesNotContain("MyTopSecretKey", protectedValue);
    }

    [Fact]
    public void Unprotect_RejectsTampering()
    {
        var key = Convert.ToBase64String(new byte[32]);
        var protector = new AesGcmSecretProtector(ProviderWithEnv(_tempDir, key));

        var protectedValue = protector.Protect("node64_abc");
        var bytes = Convert.FromBase64String(protectedValue[5..]);
        bytes[^1] ^= 0xFF; // flip a tag bit
        var tampered = "SELY1" + Convert.ToBase64String(bytes);

        Assert.Null(protector.Unprotect(tampered));
    }

    [Fact]
    public void Unprotect_FailsWithDifferentKey()
    {
        var keyA = Convert.ToBase64String(new byte[32]);
        var otherKey = Convert.ToBase64String(Enumerable.Range(100, 32).Select(i => (byte)i).ToArray());
        var protectorA = new AesGcmSecretProtector(ProviderWithEnv(_tempDir, keyA));
        var protectorB = new AesGcmSecretProtector(ProviderWithEnv(_tempDir, otherKey));

        var protectedValue = protectorA.Protect("node64_abc");
        Assert.Null(protectorB.Unprotect(protectedValue));
    }

    [Fact]
    public void MasterKeyProvider_GeneratesFallbackKeyFile()
    {
        Environment.SetEnvironmentVariable("SELYTRIX_MASTER_KEY", null);
        Environment.SetEnvironmentVariable("SELYTRIX_MASTER_KEY_FILE", null);
        var provider = new MasterKeyProvider(NullLogger<MasterKeyProvider>.Instance, _tempDir);

        var key1 = provider.GetMasterKey();
        var key2 = provider.GetMasterKey();

        Assert.Equal(32, key1.Length);
        Assert.Equal(key1, key2);
        Assert.True(File.Exists(Path.Combine(_tempDir, "master.key")));
    }
}
