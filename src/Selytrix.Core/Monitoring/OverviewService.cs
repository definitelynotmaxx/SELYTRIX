using Selytrix.Contracts.Api;
using Selytrix.Contracts.Events;
using Selytrix.Contracts.Statistics;
using Selytrix.Core.Events;
using Selytrix.Domain.Entities;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Interfaces;

namespace Selytrix.Core.Monitoring;

/// <summary>Builds the aggregated overview for popup and status pill (spec PART 10.2).</summary>
public class OverviewService(MonitoringState state, IEventRepository events)
{
    private readonly MonitoringState _state = state;
    private readonly IEventRepository _events = events;

    public async Task<OverviewDto> BuildAsync(CancellationToken ct = default)
    {
        var hc = _state.GetHealthchecks();
        var m64 = _state.GetMonitor64();

        var criticalEvents = await _events.CountOpenBySeverityAsync(Severity.Critical, ct).ConfigureAwait(false);
        var warningEvents = await _events.CountOpenBySeverityAsync(Severity.Warning, ct).ConfigureAwait(false);

        EventDto? primary = null;
        var primaryProblem = (await _events.QueryAsync(new EventQuery(Take: 1, OpenOnly: true), ct).ConfigureAwait(false)).FirstOrDefault();
        if (primaryProblem is not null)
        {
            primary = EventEngine.ToDto(primaryProblem);
        }

        int? cpu = null, ram = null, storage = null;
        var statistics = new StatisticsService(_state).ComputeValues();
        foreach (var s in statistics)
        {
            if (s.Freshness == DataFreshness.Unavailable) continue;
            switch (s.Id)
            {
                case "monitor64.cpu.average": cpu = (int?)Math.Round(s.Value ?? 0); break;
                case "monitor64.ram.average": ram = (int?)Math.Round(s.Value ?? 0); break;
                case "monitor64.storage.average": storage = (int?)Math.Round(s.Value ?? 0); break;
            }
        }

        var sources = new List<SourceHealthDto>
        {
            ToSourceDto(_state.HealthchecksHealth),
            ToSourceDto(_state.Monitor64Health),
        };

        return new OverviewDto(
            GeneratedAt: DateTimeOffset.UtcNow,
            HostsTotal: m64?.Hosts.Count ?? 0,
            HostsOnline: m64?.Hosts.Count(h => h.Up == true) ?? 0,
            HostsWithProblems: m64?.Problems.Count(p => p.IsOpen) ?? 0,
            ChecksTotal: hc?.Checks.Count ?? 0,
            ChecksOk: hc?.Checks.Count(c => c.State == "OK") ?? 0,
            ChecksFailed: hc?.Checks.Count(c => c.State == "DOWN") ?? 0,
            ChecksPaused: hc?.Checks.Count(c => c.Paused) ?? 0,
            ChecksInMaintenance: hc?.Checks.Count(c => c.InMaintenance) ?? 0,
            ActiveIncidents: hc?.OpenIncidents.Count ?? 0,
            OpenProblems: criticalEvents + warningEvents,
            CriticalProblems: criticalEvents,
            Warnings: warningEvents,
            PendingUpdates: statistics.FirstOrDefault(s => s.Id == "updates.pending").Value is { } u ? (int)u : 0,
            CpuAveragePercent: cpu,
            RamAveragePercent: ram,
            StorageAveragePercent: storage,
            Sources: sources,
            PrimaryProblem: primary);
    }

    private static SourceHealthDto ToSourceDto(SourceHealth h) =>
        new(h.Source, (DataFreshnessDto)(int)h.Freshness, h.LastSuccessAt, h.LastError);
}
