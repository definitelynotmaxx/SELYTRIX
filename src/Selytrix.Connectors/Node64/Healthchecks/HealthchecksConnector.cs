using Selytrix.Connectors.Node64.Models;

namespace Selytrix.Connectors.Node64.Healthchecks;

/// <summary>Read-only access to the Node64 health checks module (spec PART 4.6).</summary>
public interface IHealthchecksConnector
{
    Task<HealthchecksSnapshot> GetSnapshotAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NormalizedCheck>> GetChecksAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NormalizedIncident>> GetOpenIncidentsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<NormalizedHealthEvent>> GetEventsAsync(int limit = 100, CancellationToken ct = default);
    Task<IReadOnlyList<NormalizedMaintenanceWindow>> GetMaintenanceAsync(CancellationToken ct = default);
    Task<NormalizedCheckStats?> GetCheckStatsAsync(string checkToken, string range = "24h", CancellationToken ct = default);
}

public sealed class HealthchecksConnector : IHealthchecksConnector
{
    private readonly Node64Transport _transport;

    public HealthchecksConnector(Node64Transport transport) => _transport = transport;

    public async Task<IReadOnlyList<NormalizedCheck>> GetChecksAsync(CancellationToken ct = default)
    {
        var root = await _transport.GetJsonAsync("checks", ct).ConfigureAwait(false);
        return HealthchecksMapper.MapChecks(root);
    }

    public async Task<IReadOnlyList<NormalizedIncident>> GetOpenIncidentsAsync(CancellationToken ct = default)
    {
        var root = await _transport.GetJsonAsync("incidents", ct).ConfigureAwait(false);
        return HealthchecksMapper.MapIncidents(root).Where(i => i.IsOpen).ToList();
    }

    public async Task<IReadOnlyList<NormalizedHealthEvent>> GetEventsAsync(int limit = 100, CancellationToken ct = default)
    {
        var root = await _transport.GetJsonAsync($"events?limit={Math.Clamp(limit, 1, 500)}", ct).ConfigureAwait(false);
        return HealthchecksMapper.MapEvents(root);
    }

    public async Task<IReadOnlyList<NormalizedMaintenanceWindow>> GetMaintenanceAsync(CancellationToken ct = default)
    {
        var root = await _transport.GetJsonAsync("maintenance", ct).ConfigureAwait(false);
        return HealthchecksMapper.MapMaintenance(root);
    }

    public async Task<NormalizedCheckStats?> GetCheckStatsAsync(string checkToken, string range = "24h", CancellationToken ct = default)
    {
        var root = await _transport.GetJsonAsync($"checks/{Uri.EscapeDataString(checkToken)}/stats?range={range}", ct).ConfigureAwait(false);
        return HealthchecksMapper.MapStats(checkToken, root);
    }

    public async Task<HealthchecksSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var checks = await GetChecksAsync(ct).ConfigureAwait(false);
        var incidents = await GetOpenIncidentsAsync(ct).ConfigureAwait(false);
        var events = await GetEventsAsync(ct: ct).ConfigureAwait(false);
        var maintenance = await GetMaintenanceAsync(ct).ConfigureAwait(false);
        return new HealthchecksSnapshot(checks, incidents, events, maintenance, DateTimeOffset.UtcNow);
    }
}

public static class HealthchecksMapper
{
    private static readonly Dictionary<string, (string State, DomainSeverity Severity)> StateMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ok"] = ("OK", DomainSeverity.Information),
        ["up"] = ("OK", DomainSeverity.Information),
        ["down"] = ("DOWN", DomainSeverity.Critical),
        ["critical"] = ("DOWN", DomainSeverity.Critical),
        ["stabilizing"] = ("STABILIZING", DomainSeverity.Warning),
        ["flapping"] = ("FLAPPING", DomainSeverity.Warning),
        ["dependent"] = ("DEPENDENT", DomainSeverity.Warning),
        ["partially down"] = ("PARTIALLY_DOWN", DomainSeverity.Warning),
        ["partially_down"] = ("PARTIALLY_DOWN", DomainSeverity.Warning),
        ["partial"] = ("PARTIALLY_DOWN", DomainSeverity.Warning),
        ["not monitored"] = ("NOT_MONITORED", DomainSeverity.Warning),
        ["not_monitored"] = ("NOT_MONITORED", DomainSeverity.Warning),
        ["unchecked"] = ("NOT_MONITORED", DomainSeverity.Warning),
        ["quota used up"] = ("QUOTA", DomainSeverity.Warning),
        ["pending"] = ("PENDING", DomainSeverity.Information),
        ["paused"] = ("PAUSED", DomainSeverity.Information),
    };

    // Severity is kept local to the connector; Core maps it onto Selytrix.Domain.Severity.
    public enum DomainSeverity { Information, Warning, Critical }

    /// <summary>Normalizes a Node64 check state to one of the documented states (tolerant casing).</summary>
    public static string NormalizeState(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "UNKNOWN";
        return StateMap.TryGetValue(raw.Trim(), out var mapped) ? mapped.State : raw.Trim().ToUpperInvariant();
    }

    public static DomainSeverity SeverityForState(string normalizedState) =>
        normalizedState switch
        {
            "DOWN" => DomainSeverity.Critical,
            "STABILIZING" or "FLAPPING" or "PARTIALLY_DOWN" or "NOT_MONITORED" or "QUOTA" => DomainSeverity.Warning,
            _ => DomainSeverity.Information,
        };

    public static IReadOnlyList<NormalizedCheck> MapChecks(JsonElement root)
    {
        var checks = new List<NormalizedCheck>();
        foreach (var e in Mapping.JsonTolerant.Items(root))
        {
            var token = Mapping.JsonTolerant.Str(e, "token", "id");
            if (token is null) continue;

            var stateRaw = Mapping.JsonTolerant.Str(e, "state", "status");
            // "state" may itself be an object ({state: "...", unchecked: true}).
            if (stateRaw is null && e.TryGetProperty("state", out var stateObj) && stateObj.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                if (Mapping.JsonTolerant.Bool(stateObj, "unchecked") == true)
                {
                    stateRaw = "not monitored";
                }
                else
                {
                    stateRaw = Mapping.JsonTolerant.Str(stateObj, "state", "status", "name");
                }
            }

            checks.Add(new NormalizedCheck(
                Token: token,
                Name: Mapping.JsonTolerant.Str(e, "name", "title") ?? token,
                Type: Mapping.JsonTolerant.Str(e, "type", "check_type") ?? "unknown",
                Group: Mapping.JsonTolerant.Str(e, "group"),
                Tags: Mapping.JsonTolerant.StrList(e, "tags"),
                State: NormalizeState(stateRaw),
                Paused: Mapping.JsonTolerant.Bool(e, "paused") ?? NormalizeState(stateRaw) == "PAUSED",
                InMaintenance: Mapping.JsonTolerant.Bool(e, "in_maintenance", "maintenance") ?? false,
                LatencyMs: Mapping.JsonTolerant.Num(e, "latency_ms", "latency", "response_time_ms"),
                LastCheckedAt: Mapping.JsonTolerant.Time(e, "last_checked_at", "last_run", "last_measurement_at", "last_check_at"),
                LastReason: Mapping.JsonTolerant.Str(e, "reason", "last_reason", "message"),
                RawJson: Mapping.JsonTolerant.Raw(e)));
        }
        return checks;
    }

    public static IReadOnlyList<NormalizedIncident> MapIncidents(JsonElement root)
    {
        var incidents = new List<NormalizedIncident>();
        foreach (var e in Mapping.JsonTolerant.Items(root))
        {
            var started = Mapping.JsonTolerant.Time(e, "started_at", "start", "opened_at", "time", "created_at");
            var ended = Mapping.JsonTolerant.Time(e, "ended_at", "end", "resolved_at", "closed_at");
            incidents.Add(new NormalizedIncident(
                Id: Mapping.JsonTolerant.Str(e, "id", "incident_id"),
                CheckToken: Mapping.JsonTolerant.Str(e, "check_token", "token"),
                CheckName: Mapping.JsonTolerant.Str(e, "check_name", "name"),
                State: NormalizeState(Mapping.JsonTolerant.Str(e, "state", "status")),
                Reason: Mapping.JsonTolerant.Str(e, "reason", "message", "text"),
                StartedAt: started,
                EndedAt: ended,
                IsOpen: ended is null));
        }
        return incidents;
    }

    public static IReadOnlyList<NormalizedHealthEvent> MapEvents(JsonElement root)
    {
        var events = new List<NormalizedHealthEvent>();
        foreach (var e in Mapping.JsonTolerant.Items(root))
        {
            events.Add(new NormalizedHealthEvent(
                Id: Mapping.JsonTolerant.Str(e, "id", "event_id"),
                CheckToken: Mapping.JsonTolerant.Str(e, "check_token", "token"),
                CheckName: Mapping.JsonTolerant.Str(e, "check_name", "name"),
                Type: Mapping.JsonTolerant.Str(e, "type", "event", "kind") ?? "event",
                Message: Mapping.JsonTolerant.Str(e, "message", "text", "reason", "description"),
                Timestamp: Mapping.JsonTolerant.Time(e, "time", "timestamp", "created_at", "at")));
        }
        return events;
    }

    public static IReadOnlyList<NormalizedMaintenanceWindow> MapMaintenance(JsonElement root)
    {
        var windows = new List<NormalizedMaintenanceWindow>();
        foreach (var e in Mapping.JsonTolerant.Items(root))
        {
            windows.Add(new NormalizedMaintenanceWindow(
                Id: Mapping.JsonTolerant.Str(e, "id"),
                Name: Mapping.JsonTolerant.Str(e, "name", "title") ?? "(unnamed)",
                Start: Mapping.JsonTolerant.Time(e, "start", "start_at", "start_time", "from"),
                End: Mapping.JsonTolerant.Time(e, "end", "end_at", "end_time", "until"),
                Active: Mapping.JsonTolerant.Bool(e, "active", "enabled") ?? true,
                Scope: Mapping.JsonTolerant.Str(e, "scope", "target")));
        }
        return windows;
    }

    public static NormalizedCheckStats? MapStats(string checkToken, JsonElement root)
    {
        var e = Mapping.JsonTolerant.Obj(root, "data", "stats") ?? (root.ValueKind == System.Text.Json.JsonValueKind.Object ? root : (System.Text.Json.JsonElement?)null);
        if (e is null) return null;
        var availability = Mapping.JsonTolerant.Num(e.Value, "availability", "uptime", "uptime_percent", "availability_percent");
        if (availability is > 1 && availability <= 100) { /* percentage */ }
        return new NormalizedCheckStats(
            CheckToken: checkToken,
            AvailabilityPercent: availability,
            LatencyAvgMs: Mapping.JsonTolerant.Num(e.Value, "latency_avg", "avg_latency_ms", "latency_avg_ms", "average_latency"),
            LatencyMinMs: Mapping.JsonTolerant.Num(e.Value, "latency_min", "min_latency_ms"),
            LatencyMaxMs: Mapping.JsonTolerant.Num(e.Value, "latency_max", "max_latency_ms"));
    }
}
