namespace Selytrix.Connectors.Node64;

/// <summary>Configuration of one Node64 connection. Base URL and key are never hard-coded.</summary>
public sealed class Node64ClientOptions
{
    /// <summary>Base URL including scheme, e.g. <c>http://node64.lan:8080</c>. No trailing slash required.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>API key (<c>node64_…</c>). Sent only as <c>Authorization: Bearer</c>.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Per-request timeout (Node64 total timeout guidance).</summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>Maximum number of retries for transient failures (exponential backoff with jitter).</summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>Base delay for exponential backoff.</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromMilliseconds(800);

    /// <summary>Upper bound for backoff delays.</summary>
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Optional pinned TLS certificate SHA-256 fingerprint for self-signed certificates.
    /// Never a blanket "accept all certificates" switch (spec PART 14).
    /// </summary>
    public string? CertificateFingerprint { get; set; }

    /// <summary>True when BaseUrl uses plain HTTP; drives the plaintext warning in the UI.</summary>
    public bool IsHttp => BaseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
}
