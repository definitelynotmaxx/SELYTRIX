using Selytrix.Domain.Enums;

namespace Selytrix.Domain.Entities;

/// <summary>A configured data source integration (currently: Node64).</summary>
public class Integration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public IntegrationType Type { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Base URL of the source API, without trailing slash.</summary>
    public string BaseUrl { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Reference to the encrypted secret (never the secret itself). The key material
    /// is stored in a separate, protected file managed by <c>ISecretProtector</c>.
    /// </summary>
    public string SecretReference { get; set; } = string.Empty;

    public DateTimeOffset? LastSuccessAt { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A monitored entity reported by an integration (check, host, service, ...).</summary>
public class Resource
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid IntegrationId { get; set; }

    /// <summary>Stable identifier in the source system (e.g. Node64 check token, Monitor64 host uid).</summary>
    public string ExternalId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ResourceType { get; set; } = string.Empty;
    public ResourceStatus Status { get; set; } = ResourceStatus.Unknown;
    public DateTimeOffset? LastSeenAt { get; set; }

    /// <summary>Additional source data (groups, tags, host assignment, ...). Not trusted input.</summary>
    public string? MetadataJson { get; set; }
}

/// <summary>An event (problem, warning or recovery) recognized by the event engine.</summary>
public class EventEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid IntegrationId { get; set; }

    /// <summary>Identifier of the event in the source system, when available.</summary>
    public string? ExternalEventId { get; set; }
    public Guid? ResourceId { get; set; }

    /// <summary>Key used to deduplicate recurring reports of the same problem.</summary>
    public string DeduplicationKey { get; set; } = string.Empty;
    public Severity Severity { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public EventStatus Status { get; set; } = EventStatus.Open;

    public DateTimeOffset FirstSeenAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastSeenAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public string? RawMetadataJson { get; set; }
}

/// <summary>Status transition of an event; powers the event history and recovery detection.</summary>
public class EventHistoryEntry
{
    public long Id { get; set; }
    public Guid EventId { get; set; }
    public EventStatus? PreviousStatus { get; set; }
    public EventStatus NewStatus { get; set; }
    public DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? Reason { get; set; }
}

/// <summary>Point-in-time snapshot of a single health check.</summary>
public class HealthcheckSnapshot
{
    public long Id { get; set; }
    public string ExternalCheckId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public double? LatencyMs { get; set; }
    public DateTimeOffset? LastCheckedAt { get; set; }
    public DateTimeOffset SampledAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A single recorded metric value for a resource.</summary>
public class MetricSnapshot
{
    public long Id { get; set; }
    public Guid? ResourceId { get; set; }
    public string MetricName { get; set; } = string.Empty;
    public double MetricValue { get; set; }
    public string? Unit { get; set; }
    public DateTimeOffset RecordedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Per-endpoint synchronization progress of an integration.</summary>
public class SyncState
{
    public long Id { get; set; }
    public Guid IntegrationId { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public DateTimeOffset? LastSuccessAt { get; set; }
    public string? LastError { get; set; }
    public int ConsecutiveFailures { get; set; }
    public string? LastCursor { get; set; }
}

/// <summary>Registered desktop client; used for diagnostics and connection accounting.</summary>
public class ClientRegistry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ClientName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastSeenAt { get; set; } = DateTimeOffset.UtcNow;
    public bool Enabled { get; set; } = true;
}
