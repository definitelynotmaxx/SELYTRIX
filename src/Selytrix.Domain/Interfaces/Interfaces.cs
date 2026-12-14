using Selytrix.Domain.Entities;
using Selytrix.Domain.Enums;

namespace Selytrix.Domain.Interfaces;

/// <summary>Persistence abstraction for events and their history.</summary>
public interface IEventRepository
{
    Task<EventEntity?> FindOpenByDeduplicationKeyAsync(string deduplicationKey, CancellationToken ct = default);
    Task<EventEntity?> FindLatestByDeduplicationKeyAsync(string deduplicationKey, CancellationToken ct = default);
    Task AddAsync(EventEntity evt, CancellationToken ct = default);
    Task AddHistoryAsync(EventHistoryEntry entry, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<EventEntity>> QueryAsync(EventQuery query, CancellationToken ct = default);
    Task<EventEntity?> GetAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<EventHistoryEntry>> GetHistoryAsync(Guid eventId, CancellationToken ct = default);
    Task<int> CountOpenBySeverityAsync(Severity severity, CancellationToken ct = default);
}

/// <summary>Query parameters for the event list.</summary>
public record EventQuery(
    int Skip = 0,
    int Take = 50,
    EventStatus? Status = null,
    Severity? Severity = null,
    string? Category = null,
    Guid? ResourceId = null,
    bool OpenOnly = false);

/// <summary>Persistence abstraction for resources (checks, hosts, ...).</summary>
public interface IResourceRepository
{
    Task<Resource?> FindByExternalIdAsync(Guid integrationId, string externalId, CancellationToken ct = default);
    Task UpsertAsync(Resource resource, CancellationToken ct = default);
    Task<IReadOnlyList<Resource>> ListAsync(string? resourceType = null, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>Persistence abstraction for metric and healthcheck snapshots.</summary>
public interface IMetricRepository
{
    Task AddMetricsAsync(IEnumerable<MetricSnapshot> metrics, CancellationToken ct = default);
    Task AddHealthcheckSnapshotAsync(HealthcheckSnapshot snapshot, CancellationToken ct = default);
    Task<IReadOnlyList<MetricSnapshot>> GetLatestPerMetricAsync(DateTimeOffset since, CancellationToken ct = default);
    Task<DateTimeOffset?> GetLatestRecordedAtAsync(string metricName, CancellationToken ct = default);
    Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default);
}
