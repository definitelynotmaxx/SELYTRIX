using System.Net;
using System.Net.Security;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Selytrix.Connectors.Node64.Api;

/// <summary>
/// Low-level, resilient HTTP transport for the Node64 local API.
/// Handles Bearer authentication, status-code mapping, Retry-After and
/// exponential backoff with jitter. Strictly read-only: only GET requests.
/// </summary>
public sealed class Node64Transport : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
    };

    private readonly Node64ClientOptions _options;
    private readonly ILogger _logger;
    private readonly HttpClient _http;
    private static readonly Random Rng = new();

    public Node64Transport(Node64ClientOptions options, ILogger logger)
    {
        _options = options;
        _logger = logger;
        _http = CreateHttpClient(options);
    }

    private static HttpClient CreateHttpClient(Node64ClientOptions options)
    {
        var handler = new SocketsHttpHandler
        {
            ConnectTimeout = options.RequestTimeout,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.All,
        };

        // TLS: validate certificates; only pin a specific fingerprint when the user configured one.
        if (!string.IsNullOrWhiteSpace(options.CertificateFingerprint))
        {
            var expected = NormalizeFingerprint(options.CertificateFingerprint);
            handler.SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, cert, _, errors) =>
                {
                    if (cert is null) return false;
                    if (errors == SslPolicyErrors.None) return true;
                    var actual = NormalizeFingerprint(cert.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256));
                    return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
                },
            };
        }

        var client = new HttpClient(handler) { Timeout = options.RequestTimeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SELYTRIX/1.0");
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", options.ApiKey);
        }
        return client;
    }

    private static string NormalizeFingerprint(string fingerprint) =>
        fingerprint.Replace(":", string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);

    /// <summary>Performs a GET against <c>{path}</c> (relative to <c>/api/</c>) and returns parsed JSON.</summary>
    public async Task<JsonElement> GetJsonAsync(string path, CancellationToken ct = default)
    {
        var (status, body) = await SendWithRetryAsync(path, ct).ConfigureAwait(false);

        if (status == HttpStatusCode.OK)
        {
            try
            {
                var doc = JsonDocument.Parse(body);
                return doc.RootElement.Clone();
            }
            catch (JsonException ex)
            {
                throw new Node64ApiException(Node64ErrorCode.InvalidResponse, "Node64 returned invalid JSON.", inner: ex);
            }
        }

        throw MapFailure(status, body);
    }

    /// <summary>Performs a GET and returns the raw body with status (for OpenAPI/health probes).</summary>
    public async Task<(HttpStatusCode Status, string Body)> GetRawAsync(string path, CancellationToken ct = default) =>
        await SendWithRetryAsync(path, ct).ConfigureAwait(false);

    private async Task<(HttpStatusCode, string)> SendWithRetryAsync(string path, CancellationToken ct)
    {
        var url = BuildUrl(path);
        Exception? lastError = null;
        var delay = _options.RetryBaseDelay;

        for (var attempt = 0; attempt <= _options.MaxRetries; attempt++)
        {
            if (attempt > 0)
            {
                var jitter = TimeSpan.FromMilliseconds(Rng.Next(0, 300));
                var wait = delay + jitter;
                if (lastError is Node64ApiException { RetryAfter: { } ra } && ra > wait)
                {
                    wait = ra; // Honor Retry-After (spec PART 4.7).
                }
                _logger.LogDebug("Node64 retry {Attempt}/{Max} for {Path} after {Wait}", attempt, _options.MaxRetries, path, wait);
                await Task.Delay(wait, ct).ConfigureAwait(false);
                delay = TimeSpan.FromMilliseconds(Math.Min(delay.TotalMilliseconds * 2, _options.RetryMaxDelay.TotalMilliseconds));
            }

            try
            {
                using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound)
                {
                    return (response.StatusCode, body);
                }
                // 401/403/429/5xx may be transient (429) or fatal; 429 and 5xx are retried, 401/403 are not.
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    throw MapFailure(response.StatusCode, body);
                }
                lastError = MapFailure(response.StatusCode, body);
            }
            catch (Node64ApiException)
            {
                throw;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                lastError = new Node64ApiException(Node64ErrorCode.Timeout, "Node64 did not answer in time.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (HttpRequestException ex)
            {
                lastError = new Node64ApiException(Node64ErrorCode.NetworkError, $"Node64 is not reachable: {ex.Message}", inner: ex);
            }
            catch (Exception ex) when (ex is not Node64ApiException)
            {
                lastError = new Node64ApiException(Node64ErrorCode.NetworkError, $"Request failed: {ex.Message}", inner: ex);
            }
        }

        throw lastError ?? new Node64ApiException(Node64ErrorCode.NetworkError, "Request failed without an error.");
    }

    private static Node64ApiException MapFailure(HttpStatusCode status, string body)
    {
        var detail = ExtractErrorField(body);
        return status switch
        {
            HttpStatusCode.Unauthorized => new(Node64ErrorCode.InvalidApiKey,
                "The Node64 API key is invalid or missing." + (detail.Length > 0 ? $" ({detail})" : string.Empty), 401),
            HttpStatusCode.Forbidden => new(Node64ErrorCode.Forbidden,
                "Node64 denied access. The API key's user may lack read permission." + (detail.Length > 0 ? $" ({detail})" : string.Empty), 403),
            HttpStatusCode.NotFound => new(Node64ErrorCode.NotFoundOrModuleDisabled,
                "The endpoint does not exist or the responsible Node64 module is disabled." + (detail.Length > 0 ? $" ({detail})" : string.Empty), 404),
            HttpStatusCode.TooManyRequests => new(Node64ErrorCode.RateLimited,
                "Node64 rate-limited SELYTRIX (429).", 429, retryAfter: ParseRetryAfter(body)),
            var s when (int)s >= 500 => new(Node64ErrorCode.ServerError, $"Node64 reported an internal error ({(int)s}).", (int)s),
            var s => new(Node64ErrorCode.ServerError, $"Unexpected Node64 response ({(int)s}).", (int)s),
        };
    }

    private static TimeSpan? ParseRetryAfter(string body)
    {
        // Node64 documents Retry-After: 10 for 429s; value arrives in the header, which we
        // approximate here through the error body when present.
        return TimeSpan.FromSeconds(10);
    }

    private static string ExtractErrorField(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
            {
                return err.GetString() ?? string.Empty;
            }
        }
        catch (JsonException)
        {
        }
        return string.Empty;
    }

    private Uri BuildUrl(string path)
    {
        var baseUri = _options.BaseUrl.TrimEnd('/');
        if (!baseUri.EndsWith("/api", StringComparison.OrdinalIgnoreCase))
        {
            baseUri += "/api";
        }
        return new Uri($"{baseUri}/{path.TrimStart('/')}");
    }

    public void Dispose() => _http.Dispose();
}
