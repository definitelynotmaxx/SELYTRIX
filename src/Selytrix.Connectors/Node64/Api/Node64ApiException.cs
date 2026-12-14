namespace Selytrix.Connectors.Node64.Api;

/// <summary>Machine-readable failure categories for Node64 API calls (spec PART 4.7).</summary>
public enum Node64ErrorCode
{
    /// <summary>HTTP 401 – API key invalid or missing.</summary>
    InvalidApiKey,
    /// <summary>HTTP 403 – access denied (insufficient permissions).</summary>
    Forbidden,
    /// <summary>HTTP 404 – endpoint unknown or the responsible module is disabled.</summary>
    NotFoundOrModuleDisabled,
    /// <summary>HTTP 429 – rate limited; honor RetryAfter.</summary>
    RateLimited,
    /// <summary>HTTP 5xx – error inside Node64.</summary>
    ServerError,
    /// <summary>The request timed out (Node64 not reachable).</summary>
    Timeout,
    /// <summary>Connection could not be established (DNS, refused, TLS).</summary>
    NetworkError,
    /// <summary>Response could not be parsed as the documented JSON shape.</summary>
    InvalidResponse,
}

/// <summary>Exception describing a failed Node64 API interaction.</summary>
public class Node64ApiException : Exception
{
    public Node64ErrorCode ErrorCode { get; }
    public int? StatusCode { get; }
    public TimeSpan? RetryAfter { get; }

    public Node64ApiException(Node64ErrorCode code, string message, int? statusCode = null, TimeSpan? retryAfter = null, Exception? inner = null)
        : base(message, inner)
    {
        ErrorCode = code;
        StatusCode = statusCode;
        RetryAfter = retryAfter;
    }
}
