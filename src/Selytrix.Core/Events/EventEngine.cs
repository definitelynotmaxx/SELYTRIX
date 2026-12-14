using Microsoft.Extensions.Logging;
using Selytrix.Contracts.Events;
using Selytrix.Core.Realtime;
using Selytrix.Domain.Entities;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace Selytrix.Core.Events;

/// <summary>Input for the event engine: a detected problem, warning or status change.</summary>
public record EventCandidate(
    Guid IntegrationId,
    string DeduplicationKey,
    Severity Severity,
    string Category,
    string Title,
    string? Description,
    Guid? ResourceId = null,
    string? ExternalEventId = null,
    string? RawJson = null);

/// <summary>
/// Central event engine (spec PART 7.1): deduplicates recurring reports, escalates or
/// de-escalates severity, resolves recovered problems, records history and pushes live updates.
/// </summary>
public class EventEngine
{
    private readonly IEventRepository _events;
    private readonly ILogger<EventEngine> _logger;
    private readonly IHubContext<UpdatesHub> _hub;

    public EventEngine(IEventRepository events, IHubContext<UpdatesHub> hub, ILogger<EventEngine> logger)
    {
        _events = events;
        _hub = hub;
        _logger = logger;
    }

    /// <summary>Raises or refreshes an event. Returns the stored event.</summary>
    public async Task<EventEntity> RaiseOrUpdateAsync(EventCandidate candidate, CancellationToken ct = default)
    {
        var existing = await _events.FindOpenByDeduplicationKeyAsync(candidate.DeduplicationKey, ct).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        EventEntity evt;
        EventStatusDto? signalKind = null;

        if (existing is null)
        {
            evt = new EventEntity
            {
                IntegrationId = candidate.IntegrationId,
                ExternalEventId = candidate.ExternalEventId,
                ResourceId = candidate.ResourceId,
                DeduplicationKey = candidate.DeduplicationKey,
                Severity = candidate.Severity,
                Category = candidate.Category,
                Title = candidate.Title,
                Description = candidate.Description,
                Status = EventStatus.Open,
                FirstSeenAt = now,
                LastSeenAt = now,
                RawMetadataJson = candidate.RawJson,
            };
            await _events.AddAsync(evt, ct).ConfigureAwait(false);
            await _events.AddHistoryAsync(new EventHistoryEntry
            {
                EventId = evt.Id,
                PreviousStatus = null,
                NewStatus = EventStatus.Open,
                ChangedAt = now,
                Reason = "New problem detected",
            }, ct).ConfigureAwait(false);
            signalKind = EventStatusDto.Open;
        }
        else
        {
            evt = existing;
            var changed = false;
            if (evt.Severity != candidate.Severity)
            {
                evt.Severity = candidate.Severity;
                changed = true;
            }
            if (evt.Status == EventStatus.Acknowledged && candidate.Severity is Severity.Critical)
            {
                // Acknowledgement is dropped when things get worse.
                evt.Status = EventStatus.Open;
                evt.AcknowledgedAt = null;
                changed = true;
            }
            evt.LastSeenAt = now;
            if (changed)
            {
                await _events.AddHistoryAsync(new EventHistoryEntry
                {
                    EventId = evt.Id,
                    PreviousStatus = evt.Status,
                    NewStatus = evt.Status,
                    ChangedAt = now,
                    Reason = $"Severity/state updated ({candidate.Severity})",
                }, ct).ConfigureAwait(false);
                signalKind = EventStatusDto.Open;
            }
        }

        await _events.SaveChangesAsync(ct).ConfigureAwait(false);

        var dto = ToDto(evt);
        try
        {
            if (signalKind == EventStatusDto.Open)
            {
                await _hub.Clients.All.SendAsync("event.created", new EventCreatedPayload(dto), ct).ConfigureAwait(false);
            }
            else
            {
                await _hub.Clients.All.SendAsync("event.updated", new EventUpdatedPayload(dto), ct).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not broadcast event update over SignalR.");
        }
        return evt;
    }

    /// <summary>
    /// Resolves open events of a category whose dedup keys are no longer active
    /// (recovery detection, spec PART 7.1 step "Entwarnung").
    /// </summary>
    public async Task<int> ResolveMissingAsync(string category, IReadOnlySet<string> activeDedupKeys, CancellationToken ct = default)
    {
        var openEvents = await _events.QueryAsync(new EventQuery(Take: 500, Category: category, OpenOnly: true), ct).ConfigureAwait(false);
        var resolved = new List<EventEntity>();
        var now = DateTimeOffset.UtcNow;
        foreach (var evt in openEvents)
        {
            if (activeDedupKeys.Contains(evt.DeduplicationKey)) continue;

            var previous = evt.Status;
            evt.Status = EventStatus.Resolved;
            evt.ResolvedAt = now;
            await _events.AddHistoryAsync(new EventHistoryEntry
            {
                EventId = evt.Id,
                PreviousStatus = previous,
                NewStatus = EventStatus.Resolved,
                ChangedAt = now,
                Reason = "Problem no longer reported by the source",
            }, ct).ConfigureAwait(false);
            resolved.Add(evt);
        }
        if (resolved.Count > 0)
        {
            await _events.SaveChangesAsync(ct).ConfigureAwait(false);
            _logger.LogInformation("Resolved {Count} events in category {Category}.", resolved.Count, category);
            foreach (var evt in resolved)
            {
                await BroadcastResolvedAsync(evt, ct).ConfigureAwait(false);
            }
        }
        return resolved.Count;
    }

    /// <summary>Broadcasts resolution of a specific event (called after ResolveMissingAsync by the sync).</summary>
    public async Task BroadcastResolvedAsync(EventEntity evt, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync("event.resolved", new EventResolvedPayload(ToDto(evt)), ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not broadcast event.resolved over SignalR.");
        }
    }

    public static EventDto ToDto(EventEntity e, string resourceName = "") => new(
        e.Id,
        e.ExternalEventId,
        e.ResourceId,
        resourceName,
        (SeverityDto)(int)e.Severity,
        e.Category,
        e.Title,
        e.Description,
        (EventStatusDto)(int)e.Status,
        e.FirstSeenAt,
        e.LastSeenAt,
        e.ResolvedAt,
        e.AcknowledgedAt);
}
