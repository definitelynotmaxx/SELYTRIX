using Selytrix.Domain.Enums;

namespace Selytrix.Domain.Models;

/// <summary>
/// Definition of a statistic the Core can provide to clients. IDs are internal
/// SELYTRIX identifiers (e.g. <c>monitor64.cpu.average</c>) and make no claims about
/// concrete Node64 JSON fields.
/// </summary>
public record StatisticDefinition(
    string Id,
    string DisplayName,
    string Category,
    string? Unit,
    string Source,
    bool SupportsHostAssignment,
    string? Description = null);

/// <summary>Current value of a statistic with freshness information.</summary>
public record StatisticValue(
    string Id,
    double? Value,
    string? Unit,
    DataFreshness Freshness,
    DateTimeOffset UpdatedAt,
    Guid? HostResourceId = null,
    string? HostName = null)
{
    public bool IsNumeric => Value is not null;
}

/// <summary>Aggregated availability of the configured data sources.</summary>
public record SourceHealth(
    string Source,
    DataFreshness Freshness,
    DateTimeOffset? LastSuccessAt,
    string? LastError);
