using Selytrix.Contracts.Events;

namespace Selytrix.Contracts.Statistics;

/// <summary>A statistic offered in the catalog.</summary>
public record StatisticDefinitionDto(
    string Id,
    string DisplayName,
    string Category,
    string? Unit,
    string Source,
    bool SupportsHostAssignment,
    string? Description);

/// <summary>Current value of a statistic.</summary>
public record StatisticValueDto(
    string Id,
    double? Value,
    string? Unit,
    DataFreshnessDto Freshness,
    DateTimeOffset UpdatedAt,
    Guid? HostResourceId,
    string? HostName);

/// <summary>Health of one data source.</summary>
public record SourceHealthDto(
    string Source,
    DataFreshnessDto Freshness,
    DateTimeOffset? LastSuccessAt,
    string? LastError);

/// <summary>Aggregated overview for the popup and status pill.</summary>
public record OverviewDto(
    DateTimeOffset GeneratedAt,
    int HostsTotal,
    int HostsOnline,
    int HostsWithProblems,
    int ChecksTotal,
    int ChecksOk,
    int ChecksFailed,
    int ChecksPaused,
    int ChecksInMaintenance,
    int ActiveIncidents,
    int OpenProblems,
    int CriticalProblems,
    int Warnings,
    int PendingUpdates,
    double? CpuAveragePercent,
    double? RamAveragePercent,
    double? StorageAveragePercent,
    IReadOnlyList<SourceHealthDto> Sources,
    EventDto? PrimaryProblem);

/// <summary>Payload of the SignalR <c>overview.updated</c> message.</summary>
public record OverviewUpdatedPayload(OverviewDto Overview);

/// <summary>Payload of the SignalR <c>statistics.updated</c> message.</summary>
public record StatisticsUpdatedPayload(IReadOnlyList<StatisticValueDto> Values);

/// <summary>Payload of the SignalR <c>integration.status_changed</c> message.</summary>
public record IntegrationStatusChangedPayload(string Source, DataFreshnessDto Freshness, string? LastError);
