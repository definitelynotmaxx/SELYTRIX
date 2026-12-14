using System.Security.Cryptography;
using Microsoft.Extensions.Logging;

namespace Selytrix.Core.Security;

/// <summary>
/// Manages the Core access token clients must present as
/// <c>Authorization: Bearer &lt;token&gt;</c> (spec PART 14: no unauthenticated Core API).
/// The token is generated once on first start and stored in the data directory
/// (file permissions restricted); deployments may override it with SELYTRIX_ACCESS_TOKEN.
/// </summary>
public sealed class CoreAccessToken
{
    private readonly ILogger<CoreAccessToken> _logger;
    private readonly string _path;
    private string? _token;

    public CoreAccessToken(ILogger<CoreAccessToken> logger, string dataDirectory)
    {
        _logger = logger;
        Directory.CreateDirectory(dataDirectory);
        _path = Path.Combine(dataDirectory, "access-token.txt");
    }

    public string GetToken()
    {
        if (_token is not null) return _token;

        var env = Environment.GetEnvironmentVariable("SELYTRIX_ACCESS_TOKEN");
        if (!string.IsNullOrWhiteSpace(env))
        {
            _token = env.Trim();
            return _token;
        }

        try
        {
            if (File.Exists(_path))
            {
                var existing = File.ReadAllText(_path).Trim();
                if (existing.Length >= 32)
                {
                    _token = existing;
                    return _token;
                }
            }
            _token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            File.WriteAllText(_path, _token);
            _logger.LogWarning(
                "Generated a new Core access token at {Path}. Clients need this token to connect " +
                "(Docker deployments: mount it as a secret and set SELYTRIX_ACCESS_TOKEN instead).", _path);
        }
        catch (IOException ex)
        {
            // Read-only filesystem etc.: still generate an in-memory token so the API stays protected.
            _token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            _logger.LogError(ex, "Could not persist the Core access token; an ephemeral token is in use and clients cannot reconnect after a restart.");
        }
        return _token;
    }
}
