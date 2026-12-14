using Selytrix.Contracts.Events;

namespace Selytrix.Contracts.Api;

/// <summary>Core self-description returned by <c>GET /api/v1/bootstrap</c>.</summary>
public record BootstrapDto(
    string Product,
    string Version,
    string ApiVersion,
    DateTimeOffset ServerTimeUtc,
    IReadOnlyList<ModuleStatusDto> Modules,
    bool RequiresAuthentication,
    string? CoreName);

/// <summary>Status of one Node64 module as seen by the Core.</summary>
public record ModuleStatusDto(
    string Module,
    bool Available,
    bool EnabledInSelytrix,
    string? Detail);

/// <summary>Overall integration status of Node64.</summary>
public record Node64StatusDto(
    DataFreshnessDto Freshness,
    string? Node64Version,
    string BaseUrl,
    bool HealthchecksEnabled,
    bool Monitor64Enabled,
    DateTimeOffset? LastSuccessAt,
    string? LastError,
    string? OpenApiFetchedAt,
    IReadOnlyList<string> DetectedEndpoints);

/// <summary>Connector status for <c>GET /api/v1/integrations</c>.</summary>
public record IntegrationStatusDto(
    Guid Id,
    string Type,
    string Name,
    string BaseUrl,
    bool Enabled,
    DateTimeOffset? LastSuccessAt,
    string? LastError);

/// <summary>Request to test a Node64 connection (during onboarding or settings).</summary>
public record TestNode64Request(
    string BaseUrl,
    string? ApiKey,
    /// <summary>True when ApiKey contains a new key that should replace the stored one.</summary>
    bool ReplaceApiKey = false);

/// <summary>Result of a Node64 connection test.</summary>
public record TestNode64Result(
    bool Success,
    string? Error,
    string? ErrorCode,
    string? Node64Version,
    IReadOnlyList<string> DetectedModules,
    bool HttpWarning,
    string? CertificateFingerprint,
    IReadOnlyList<string> Warnings);

/// <summary>Persist Node64 configuration.</summary>
public record SaveNode64Request(string BaseUrl, string? ApiKey, bool HealthchecksEnabled, bool Monitor64Enabled);

/// <summary>Version information of the Core.</summary>
public record VersionDto(string Product, string Version, string ApiVersion, string Commit, DateTimeOffset BuildTimeUtc);

/// <summary>A monitored resource (check, host, ...).</summary>
public record ResourceDto(
    Guid Id,
    string ExternalId,
    string Name,
    string ResourceType,
    string Status,
    DateTimeOffset? LastSeenAt,
    string? Group);

/// <summary>Monitored resources list.</summary>
public record ResourcesDto(int Total, IReadOnlyList<ResourceDto> Items);

/// <summary>Core settings (subset the clients may read; Node64 secrets are never included).</summary>
public record CoreSettingsDto(
    int HealthchecksIntervalSeconds,
    int Monitor64IntervalSeconds,
    int EventsIntervalSeconds,
    string CoreName);

/// <summary>Updated core settings.</summary>
public record UpdateCoreSettingsRequest(
    int? HealthchecksIntervalSeconds,
    int? Monitor64IntervalSeconds,
    int? EventsIntervalSeconds,
    string? CoreName);

/// <summary>Standard error envelope.</summary>
public record ApiErrorDto(string Error, string? ErrorCode = null, string? Detail = null);
