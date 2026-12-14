namespace Selytrix.Domain.Enums;

/// <summary>Severity of an event, ordered from most to least urgent.</summary>
public enum Severity
{
    Critical = 0,
    High = 1,
    Warning = 2,
    Information = 3,
    Resolved = 4,
}

/// <summary>Lifecycle state of an event.</summary>
public enum EventStatus
{
    Open,
    Acknowledged,
    Resolved,
}

/// <summary>Freshness classification of a statistic or dataset.</summary>
public enum DataFreshness
{
    /// <summary>Value is current.</summary>
    Live,
    /// <summary>Value is the last known value but older than the expected update interval.</summary>
    Stale,
    /// <summary>The data source is unreachable; last known values are shown.</summary>
    Offline,
    /// <summary>The source never delivered this value (e.g. host type does not provide it).</summary>
    Unavailable,
}

/// <summary>Status of a monitored resource.</summary>
public enum ResourceStatus
{
    Unknown,
    Ok,
    Warning,
    Critical,
    Maintenance,
    Offline,
}

/// <summary>Known integration (data source) types.</summary>
public enum IntegrationType
{
    Node64,
}

/// <summary>Node64 modules integrated by SELYTRIX.</summary>
public enum Node64Module
{
    Healthchecks,
    Monitor64,
}
