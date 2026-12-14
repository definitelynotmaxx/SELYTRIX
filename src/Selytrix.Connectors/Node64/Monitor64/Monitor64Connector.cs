using Selytrix.Connectors.Node64.Models;

namespace Selytrix.Connectors.Node64.Monitor64;

/// <summary>Read-only access to the Node64 Monitor64 module (spec PART 4.6).</summary>
public interface IMonitor64Connector
{
    Task<Monitor64Snapshot> GetSnapshotAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NormalizedHost>> GetHostsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NormalizedProblem>> GetProblemsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NormalizedMaintenanceWindow>> GetMaintenanceAsync(CancellationToken ct = default);
}

public sealed class Monitor64Connector : IMonitor64Connector
{
    private readonly Node64Transport _transport;

    public Monitor64Connector(Node64Transport transport) => _transport = transport;

    public async Task<IReadOnlyList<NormalizedHost>> GetHostsAsync(CancellationToken ct = default)
    {
        var root = await _transport.GetJsonAsync("monitor64/hosts", ct).ConfigureAwait(false);
        return Monitor64Mapper.MapHosts(root);
    }

    public async Task<IReadOnlyList<NormalizedProblem>> GetProblemsAsync(CancellationToken ct = default)
    {
        var root = await _transport.GetJsonAsync("monitor64/problems", ct).ConfigureAwait(false);
        return Monitor64Mapper.MapProblems(root);
    }

    public async Task<IReadOnlyList<NormalizedMaintenanceWindow>> GetMaintenanceAsync(CancellationToken ct = default)
    {
        var root = await _transport.GetJsonAsync("monitor64/maintenance", ct).ConfigureAwait(false);
        return Monitor64Mapper.MapMaintenance(root);
    }

    public async Task<Monitor64Snapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var hosts = await GetHostsAsync(ct).ConfigureAwait(false);
        var problems = await GetProblemsAsync(ct).ConfigureAwait(false);
        var maintenance = await GetMaintenanceAsync(ct).ConfigureAwait(false);
        return new Monitor64Snapshot(hosts, problems, maintenance, DateTimeOffset.UtcNow);
    }
}

public static class Monitor64Mapper
{
    public static IReadOnlyList<NormalizedHost> MapHosts(JsonElement root)
    {
        var hosts = new List<NormalizedHost>();
        foreach (var e in Mapping.JsonTolerant.Items(root))
        {
            var uid = Mapping.JsonTolerant.Str(e, "uid", "id", "host_id");
            if (uid is null) continue;

            var services = new List<NormalizedService>();
            foreach (var s in Mapping.JsonTolerant.Arr(e, "services"))
            {
                var svcName = Mapping.JsonTolerant.Str(s, "name", "service", "title");
                if (svcName is null) continue;
                services.Add(new NormalizedService(
                    Name: svcName,
                    State: Mapping.JsonTolerant.Str(s, "state", "status", "level") ?? "unknown",
                    Value: Mapping.JsonTolerant.Num(s, "value", "current", "percent", "usage"),
                    Unit: Mapping.JsonTolerant.Str(s, "unit"),
                    Text: Mapping.JsonTolerant.Str(s, "text", "message", "output", "summary")));
            }

            hosts.Add(new NormalizedHost(
                Uid: uid,
                Name: Mapping.JsonTolerant.Str(e, "name", "hostname", "host") ?? uid,
                Group: Mapping.JsonTolerant.Str(e, "group", "group_name"),
                State: Mapping.JsonTolerant.Str(e, "state", "status") ?? "unknown",
                Up: Mapping.JsonTolerant.Bool(e, "up", "online", "reachable"),
                Services: services,
                RawJson: Mapping.JsonTolerant.Raw(e)));
        }
        return hosts;
    }

    public static IReadOnlyList<NormalizedProblem> MapProblems(JsonElement root)
    {
        var problems = new List<NormalizedProblem>();
        foreach (var e in Mapping.JsonTolerant.Items(root))
        {
            var levelRaw = Mapping.JsonTolerant.Str(e, "level", "severity", "state", "status") ?? "warning";
            var ended = Mapping.JsonTolerant.Time(e, "resolved_at", "ended_at", "closed_at");
            problems.Add(new NormalizedProblem(
                Id: Mapping.JsonTolerant.Str(e, "id", "problem_id"),
                HostUid: Mapping.JsonTolerant.Str(e, "host_uid", "host_id", "uid"),
                HostName: Mapping.JsonTolerant.Str(e, "host_name", "host", "hostname"),
                ServiceName: Mapping.JsonTolerant.Str(e, "service", "service_name", "name"),
                Level: levelRaw.ToLowerInvariant(),
                Text: Mapping.JsonTolerant.Str(e, "text", "message", "description", "reason"),
                OpenedAt: Mapping.JsonTolerant.Time(e, "opened_at", "opened", "created_at", "time", "start"),
                IsOpen: ended is null));
        }
        return problems;
    }

    public static IReadOnlyList<NormalizedMaintenanceWindow> MapMaintenance(JsonElement root)
    {
        var windows = new List<NormalizedMaintenanceWindow>();
        foreach (var e in Mapping.JsonTolerant.Items(root))
        {
            windows.Add(new NormalizedMaintenanceWindow(
                Id: Mapping.JsonTolerant.Str(e, "id"),
                Name: Mapping.JsonTolerant.Str(e, "name", "title", "comment", "reason") ?? "(unnamed)",
                Start: Mapping.JsonTolerant.Time(e, "start", "start_at", "start_time", "from"),
                End: Mapping.JsonTolerant.Time(e, "end", "end_at", "end_time", "until"),
                Active: Mapping.JsonTolerant.Bool(e, "active", "enabled") ?? true,
                Scope: Mapping.JsonTolerant.Str(e, "scope", "host", "target")));
        }
        return windows;
    }
}
