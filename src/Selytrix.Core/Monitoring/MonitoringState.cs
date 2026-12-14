using Selytrix.Connectors.Node64.Models;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Models;

namespace Selytrix.Core.Monitoring;

/// <summary>
/// In-memory cache of the latest connector snapshots, shared between the sync
/// background services and the API/SignalR layer. Freshness is tracked per source.
/// </summary>
public sealed class MonitoringState
{
    private readonly object _lock = new();
    private HealthchecksSnapshot? _healthchecks;
    private Monitor64Snapshot? _monitor64;

    public SourceHealth HealthchecksHealth { get; private set; } = new("healthchecks", DataFreshness.Offline, null, "not synchronized yet");
    public SourceHealth Monitor64Health { get; private set; } = new("monitor64", DataFreshness.Offline, null, "not synchronized yet");
    public Node64ConnectionInfo? ConnectionInfo { get; private set; }

    public void SetHealthchecks(HealthchecksSnapshot snapshot)
    {
        lock (_lock) _healthchecks = snapshot;
        HealthchecksHealth = new SourceHealth("healthchecks", DataFreshness.Live, snapshot.SampledAt, null);
    }

    public void SetMonitor64(Monitor64Snapshot snapshot)
    {
        lock (_lock) _monitor64 = snapshot;
        Monitor64Health = new SourceHealth("monitor64", DataFreshness.Live, snapshot.SampledAt, null);
    }

    public void SetFailure(string source, string error)
    {
        if (source == "healthchecks")
        {
            HealthchecksHealth = new SourceHealth(source, Classify(error), HealthchecksHealth.LastSuccessAt, error);
        }
        else
        {
            Monitor64Health = new SourceHealth(source, Classify(error), Monitor64Health.LastSuccessAt, error);
        }
    }

    public void SetConnectionInfo(Node64ConnectionInfo info) => ConnectionInfo = info;

    private static DataFreshness Classify(string error) =>
        error.Contains("reach", StringComparison.OrdinalIgnoreCase) || error.Contains("timeout", StringComparison.OrdinalIgnoreCase)
            ? DataFreshness.Offline
            : DataFreshness.Stale;

    public HealthchecksSnapshot? GetHealthchecks()
    {
        lock (_lock) return _healthchecks;
    }

    public Monitor64Snapshot? GetMonitor64()
    {
        lock (_lock) return _monitor64;
    }

    /// <summary>Marks sources as stale when no successful sync happened within their interval window.</summary>
    public void AgeOut(TimeSpan healthchecksWindow, TimeSpan monitor64Window)
    {
        HealthchecksHealth = AgeSource(HealthchecksHealth, healthchecksWindow);
        Monitor64Health = AgeSource(Monitor64Health, monitor64Window);
    }

    private static SourceHealth AgeSource(SourceHealth health, TimeSpan window)
    {
        if (health.Freshness == DataFreshness.Live && health.LastSuccessAt is { } at && DateTimeOffset.UtcNow - at > window)
        {
            return health with { Freshness = DataFreshness.Stale };
        }
        return health;
    }
}

/// <summary>
/// Builds the dynamic statistic catalog (spec PART 6.2) and computes current values
/// from the latest snapshots. IDs are internal SELYTRIX IDs.
/// </summary>
public class StatisticsService(MonitoringState state)
{
    private readonly MonitoringState _state = state;

    public IReadOnlyList<StatisticDefinition> BuildCatalog()
    {
        var catalog = new List<StatisticDefinition>
        {
            new("hosts.online", "Servers online", "Monitor64", null, "monitor64", true, "Reachable monitored hosts"),
            new("hosts.total", "Monitored hosts", "Monitor64", null, "monitor64", false, "All monitored hosts"),
            new("healthchecks.online", "Checks OK", "Healthchecks", null, "healthchecks", false, "Health checks in state OK"),
            new("healthchecks.total", "Health checks", "Healthchecks", null, "healthchecks", false, "All configured checks"),
            new("healthchecks.failed", "Checks down", "Healthchecks", null, "healthchecks", true, "Health checks currently down"),
            new("healthchecks.paused", "Checks paused", "Healthchecks", null, "healthchecks", false, "Paused health checks"),
            new("healthchecks.incidents", "Open incidents", "Healthchecks", null, "healthchecks", false, "Currently open incidents"),
            new("monitor64.problems", "Active problems", "Monitor64", null, "monitor64", true, "Open Monitor64 problems"),
            new("monitor64.cpu.average", "CPU", "Monitor64", "%", "monitor64", false, "Average CPU utilisation across hosts"),
            new("monitor64.ram.average", "RAM", "Monitor64", "%", "monitor64", false, "Average memory utilisation across hosts"),
            new("monitor64.storage.average", "Storage", "Monitor64", "%", "monitor64", false, "Average storage utilisation across hosts"),
            new("monitor64.warnings", "Warnings", "Monitor64", null, "monitor64", false, "Hosts in warning state"),
            new("updates.pending", "Pending updates", "Monitor64", null, "monitor64", true, "Hosts with pending software updates"),
        };

        // Values that the current Node64 installation cannot provide are still listed, but
        // consumers receive Unavailable freshness and can hide them automatically.
        return catalog;
    }

    public IReadOnlyList<StatisticValue> ComputeValues()
    {
        var values = new List<StatisticValue>();
        var hc = _state.GetHealthchecks();
        var m64 = _state.GetMonitor64();

        if (hc is not null)
        {
            var total = hc.Checks.Count;
            var ok = hc.Checks.Count(c => c.State == "OK");
            var failed = hc.Checks.Count(c => c.State == "DOWN");
            var paused = hc.Checks.Count(c => c.Paused);
            values.Add(new StatisticValue("healthchecks.total", total, null, hc.Events.Count >= 0 ? DataFreshness.Live : DataFreshness.Live, hc.SampledAt));
            values.Add(new StatisticValue("healthchecks.online", ok, null, DataFreshness.Live, hc.SampledAt));
            values.Add(new StatisticValue("healthchecks.failed", failed, null, DataFreshness.Live, hc.SampledAt));
            values.Add(new StatisticValue("healthchecks.paused", paused, null, DataFreshness.Live, hc.SampledAt));
            values.Add(new StatisticValue("healthchecks.incidents", hc.OpenIncidents.Count, null, DataFreshness.Live, hc.SampledAt));
        }
        else
        {
            AddUnavailable(values, "healthchecks.total", "healthchecks.online", "healthchecks.failed", "healthchecks.paused", "healthchecks.incidents");
        }

        if (m64 is not null)
        {
            var up = m64.Hosts.Count(h => h.Up == true);
            var total = m64.Hosts.Count;
            var withProblems = m64.Problems.Count(p => p.IsOpen);
            var warnings = m64.Hosts.Count(h => string.Equals(h.State, "warning", StringComparison.OrdinalIgnoreCase));
            values.Add(new StatisticValue("hosts.total", total, null, DataFreshness.Live, m64.SampledAt));
            values.Add(new StatisticValue("hosts.online", up, null, DataFreshness.Live, m64.SampledAt));
            values.Add(new StatisticValue("monitor64.problems", withProblems, null, DataFreshness.Live, m64.SampledAt));
            values.Add(new StatisticValue("monitor64.warnings", warnings, null, DataFreshness.Live, m64.SampledAt));

            var (cpu, ram, storage) = ComputeAverages(m64);
            values.Add(cpu is null
                ? new StatisticValue("monitor64.cpu.average", null, "%", DataFreshness.Unavailable, m64.SampledAt)
                : new StatisticValue("monitor64.cpu.average", cpu, "%", DataFreshness.Live, m64.SampledAt));
            values.Add(ram is null
                ? new StatisticValue("monitor64.ram.average", null, "%", DataFreshness.Unavailable, m64.SampledAt)
                : new StatisticValue("monitor64.ram.average", ram, "%", DataFreshness.Live, m64.SampledAt));
            values.Add(storage is null
                ? new StatisticValue("monitor64.storage.average", null, "%", DataFreshness.Unavailable, m64.SampledAt)
                : new StatisticValue("monitor64.storage.average", storage, "%", DataFreshness.Live, m64.SampledAt));

            var updates = m64.Hosts.Sum(h => h.Services.Count(s => s.Name.Contains("update", StringComparison.OrdinalIgnoreCase) && s.Value is > 0));
            values.Add(new StatisticValue("updates.pending", updates, null, DataFreshness.Live, m64.SampledAt));
        }
        else
        {
            AddUnavailable(values, "hosts.total", "hosts.online", "monitor64.problems", "monitor64.warnings",
                "monitor64.cpu.average", "monitor64.ram.average", "monitor64.storage.average", "updates.pending");
        }

        return values;
    }

    /// <summary>
    /// Computes averages from host services. Hosts that do not deliver a metric are
    /// skipped; if none delivers it, the value is Unavailable (spec PART 4.4: dynamic display).
    /// </summary>
    public static (double? Cpu, double? Ram, double? Storage) ComputeAverages(Monitor64Snapshot snapshot)
    {
        var cpus = new List<double>();
        var rams = new List<double>();
        var storages = new List<double>();

        foreach (var host in snapshot.Hosts)
        {
            foreach (var svc in host.Services)
            {
                if (svc.Value is not { } v) continue;
                var name = svc.Name.ToLowerInvariant();
                switch (svc.Unit?.ToLowerInvariant(), name)
                {
                    case ("%", _) when name.Contains("cpu"):
                        cpus.Add(v);
                        break;
                    case ("%", _) when name.Contains("ram") || name.Contains("memor"):
                        rams.Add(v);
                        break;
                    case ("%", _) when name.Contains("storage") || name.Contains("disk") || name.Contains("filesystem") || name.Contains("fs "):
                        storages.Add(v);
                        break;
                    default:
                        // Unit-less percent values from well-known service names.
                        if (name.Contains("cpu")) cpus.Add(v);
                        else if (name.Contains("ram") || name.Contains("memor")) rams.Add(v);
                        break;
                }
            }
        }

        return (
            cpus.Count > 0 ? cpus.Average() : null,
            rams.Count > 0 ? rams.Average() : null,
            storages.Count > 0 ? storages.Average() : null);
    }

    private static void AddUnavailable(List<StatisticValue> values, params string[] ids)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var id in ids)
        {
            values.Add(new StatisticValue(id, null, null, DataFreshness.Unavailable, now));
        }
    }
}
