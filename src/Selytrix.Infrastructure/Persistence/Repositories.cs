using Microsoft.EntityFrameworkCore;
using Selytrix.Domain.Entities;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Interfaces;

namespace Selytrix.Infrastructure.Persistence;

/// <summary>EF Core implementation of <see cref="IEventRepository"/>.</summary>
public class EfEventRepository(SelytrixDbContext db) : IEventRepository
{
    private readonly SelytrixDbContext _db = db;

    public Task<EventEntity?> FindOpenByDeduplicationKeyAsync(string deduplicationKey, CancellationToken ct = default) =>
        _db.Events.FirstOrDefaultAsync(e => e.DeduplicationKey == deduplicationKey && e.Status != EventStatus.Resolved, ct);

    public Task<EventEntity?> FindLatestByDeduplicationKeyAsync(string deduplicationKey, CancellationToken ct = default) =>
        _db.Events.Where(e => e.DeduplicationKey == deduplicationKey)
            .ToListAsync(ct)
            .ContinueWith(t => t.Result.OrderByDescending(e => e.LastSeenAt).FirstOrDefault(), ct);

    public async Task AddAsync(EventEntity evt, CancellationToken ct = default)
    {
        await _db.Events.AddAsync(evt, ct);
    }

    public async Task AddHistoryAsync(EventHistoryEntry entry, CancellationToken ct = default)
    {
        await _db.EventHistory.AddAsync(entry, ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);

    public async Task<IReadOnlyList<EventEntity>> QueryAsync(EventQuery query, CancellationToken ct = default)
    {
        var q = _db.Events.AsQueryable(); // tracked: the event engine mutates and saves these rows
        if (query.Status is { } status) q = q.Where(e => e.Status == status);
        if (query.OpenOnly) q = q.Where(e => e.Status != EventStatus.Resolved);
        if (query.Severity is { } sev) q = q.Where(e => e.Severity == sev);
        if (query.Category is { } cat) q = q.Where(e => e.Category == cat);
        if (query.ResourceId is { } rid) q = q.Where(e => e.ResourceId == rid);

        // SQLite cannot ORDER BY DateTimeOffset: bound the rows in SQL, sort in memory.
        var rows = await q.Take(Math.Clamp(query.Skip + query.Take, 1, 2000)).ToListAsync(ct);
        var sorted = rows
            .OrderBy(e => e.Severity)
            .ThenByDescending(e => e.LastSeenAt)
            .Skip(query.Skip)
            .Take(Math.Clamp(query.Take, 1, 500))
            .ToList();
        return sorted;
    }

    public Task<EventEntity?> GetAsync(Guid id, CancellationToken ct = default) =>
        _db.Events.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<EventHistoryEntry>> GetHistoryAsync(Guid eventId, CancellationToken ct = default)
    {
        // SQLite cannot ORDER BY DateTimeOffset: fetch and sort in memory.
        var rows = await _db.EventHistory.AsNoTracking()
            .Where(h => h.EventId == eventId)
            .ToListAsync(ct);
        return rows.OrderBy(h => h.ChangedAt).ToList();
    }

    public Task<int> CountOpenBySeverityAsync(Severity severity, CancellationToken ct = default) =>
        _db.Events.CountAsync(e => e.Severity == severity && e.Status != EventStatus.Resolved, ct);
}

/// <summary>EF Core implementation of <see cref="IResourceRepository"/>.</summary>
public class EfResourceRepository(SelytrixDbContext db) : IResourceRepository
{
    private readonly SelytrixDbContext _db = db;

    public Task<Resource?> FindByExternalIdAsync(Guid integrationId, string externalId, CancellationToken ct = default) =>
        _db.Resources.FirstOrDefaultAsync(r => r.IntegrationId == integrationId && r.ExternalId == externalId, ct);

    public async Task UpsertAsync(Resource resource, CancellationToken ct = default)
    {
        var existing = await FindByExternalIdAsync(resource.IntegrationId, resource.ExternalId, ct);
        if (existing is null)
        {
            await _db.Resources.AddAsync(resource, ct);
        }
        else
        {
            existing.Name = resource.Name;
            existing.ResourceType = resource.ResourceType;
            existing.Status = resource.Status;
            existing.LastSeenAt = resource.LastSeenAt;
            existing.MetadataJson = resource.MetadataJson;
        }
    }

    public async Task<IReadOnlyList<Resource>> ListAsync(string? resourceType = null, CancellationToken ct = default)
    {
        var q = _db.Resources.AsNoTracking().AsQueryable();
        if (resourceType is not null) q = q.Where(r => r.ResourceType == resourceType);
        return await q.OrderBy(r => r.Name).ToListAsync(ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

/// <summary>EF Core implementation of <see cref="IMetricRepository"/>.</summary>
public class EfMetricRepository(SelytrixDbContext db) : IMetricRepository
{
    private readonly SelytrixDbContext _db = db;

    public async Task AddMetricsAsync(IEnumerable<MetricSnapshot> metrics, CancellationToken ct = default) =>
        await _db.MetricSnapshots.AddRangeAsync(metrics, ct);

    public async Task AddHealthcheckSnapshotAsync(HealthcheckSnapshot snapshot, CancellationToken ct = default) =>
        await _db.HealthcheckSnapshots.AddAsync(snapshot, ct);

    public async Task<IReadOnlyList<MetricSnapshot>> GetLatestPerMetricAsync(DateTimeOffset since, CancellationToken ct = default)
    {
        // SQLite cannot ORDER BY DateTimeOffset: fetch and sort in memory.
        var rows = await _db.MetricSnapshots.AsNoTracking()
            .Where(m => m.RecordedAt >= since)
            .ToListAsync(ct);
        return rows
            .OrderByDescending(m => m.RecordedAt)
            .GroupBy(m => (m.MetricName, m.ResourceId))
            .Select(g => g.First())
            .ToList();
    }

    public Task<DateTimeOffset?> GetLatestRecordedAtAsync(string metricName, CancellationToken ct = default) =>
        _db.MetricSnapshots
            .Where(m => m.MetricName == metricName)
            .Select(m => (DateTimeOffset?)m.RecordedAt)
            .ToListAsync(ct)
            .ContinueWith(t => (DateTimeOffset?)t.Result.OrderByDescending(x => x).FirstOrDefault(), ct);

    public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default) =>
        _db.MetricSnapshots.Where(m => m.RecordedAt < cutoff).ExecuteDeleteAsync(ct);
}
