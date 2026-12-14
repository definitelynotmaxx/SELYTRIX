namespace Selytrix.Connectors.Node64.Models;

// Normalized models: SELYTRIX's internal representation of Node64 data.
// Values missing in a given Node64 version stay null – consumers must handle that
// (spec PART 4.3/4.4: "Fehlende Werte müssen entsprechend gekennzeichnet werden").

/// <summary>Connection facts gathered at connect time.</summary>
public record Node64ConnectionInfo(
    string? Node64Version,
    bool HealthchecksEnabled,
    bool Monitor64Enabled,
    IReadOnlyList<string> EnabledModules,
    IReadOnlyList<string> DetectedEndpoints,
    DateTimeOffset OpenApiFetchedAt,
    bool UsesHttp,
    IReadOnlyList<string> Warnings);

/// <summary>A health check in normalized form.</summary>
public record NormalizedCheck(
    string Token,
    string Name,
    string Type,
    string? Group,
    IReadOnlyList<string> Tags,
    string State,
    bool Paused,
    bool InMaintenance,
    double? LatencyMs,
    DateTimeOffset? LastCheckedAt,
    string? LastReason,
    string? RawJson);

/// <summary>An incident (outage) of one check.</summary>
public record NormalizedIncident(
    string? Id,
    string? CheckToken,
    string? CheckName,
    string State,
    string? Reason,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    bool IsOpen);

/// <summary>An event from the health checks event log.</summary>
public record NormalizedHealthEvent(
    string? Id,
    string? CheckToken,
    string? CheckName,
    string Type,
    string? Message,
    DateTimeOffset? Timestamp);

/// <summary>A maintenance window.</summary>
public record NormalizedMaintenanceWindow(
    string? Id,
    string Name,
    DateTimeOffset? Start,
    DateTimeOffset? End,
    bool Active,
    string? Scope);

/// <summary>Availability statistics of one check.</summary>
public record NormalizedCheckStats(
    string CheckToken,
    double? AvailabilityPercent,
    double? LatencyAvgMs,
    double? LatencyMinMs,
    double? LatencyMaxMs);

/// <summary>A monitored host in Monitor64.</summary>
public record NormalizedHost(
    string Uid,
    string Name,
    string? Group,
    string? State,
    bool? Up,
    IReadOnlyList<NormalizedService> Services,
    string? RawJson);

/// <summary>One monitored service/metric of a host (CPU, RAM, disk, temperature, container, ...).</summary>
public record NormalizedService(
    string Name,
    string State,
    double? Value,
    string? Unit,
    string? Text);

/// <summary>An open problem in Monitor64.</summary>
public record NormalizedProblem(
    string? Id,
    string? HostUid,
    string? HostName,
    string? ServiceName,
    string Level,
    string? Text,
    DateTimeOffset? OpenedAt,
    bool IsOpen);

/// <summary>Result of one Monitor64 fetch cycle.</summary>
public record Monitor64Snapshot(
    IReadOnlyList<NormalizedHost> Hosts,
    IReadOnlyList<NormalizedProblem> Problems,
    IReadOnlyList<NormalizedMaintenanceWindow> Maintenance,
    DateTimeOffset SampledAt);

/// <summary>Result of one Healthchecks fetch cycle.</summary>
public record HealthchecksSnapshot(
    IReadOnlyList<NormalizedCheck> Checks,
    IReadOnlyList<NormalizedIncident> OpenIncidents,
    IReadOnlyList<NormalizedHealthEvent> Events,
    IReadOnlyList<NormalizedMaintenanceWindow> Maintenance,
    DateTimeOffset SampledAt);
