using System.Text.Json.Serialization;

namespace Selytrix.Contracts.Events;

/// <summary>Severity as used in all API contracts (string form for wire compatibility).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SeverityDto
{
    Critical,
    High,
    Warning,
    Information,
    Resolved,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EventStatusDto
{
    Open,
    Acknowledged,
    Resolved,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DataFreshnessDto
{
    Live,
    Stale,
    Offline,
    Unavailable,
}

/// <summary>An event as delivered by the REST API and pushed over SignalR.</summary>
public record EventDto(
    Guid Id,
    string? ExternalEventId,
    Guid? ResourceId,
    string ResourceName,
    SeverityDto Severity,
    string Category,
    string Title,
    string? Description,
    EventStatusDto Status,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? AcknowledgedAt);

/// <summary>History entry of an event.</summary>
public record EventHistoryDto(
    long Id,
    Guid EventId,
    EventStatusDto? PreviousStatus,
    EventStatusDto NewStatus,
    DateTimeOffset ChangedAt,
    string? Reason);

/// <summary>Payload of the SignalR <c>event.created</c> message.</summary>
public record EventCreatedPayload(EventDto Event);

/// <summary>Payload of the SignalR <c>event.updated</c> message.</summary>
public record EventUpdatedPayload(EventDto Event);

/// <summary>Payload of the SignalR <c>event.resolved</c> message.</summary>
public record EventResolvedPayload(EventDto Event);
