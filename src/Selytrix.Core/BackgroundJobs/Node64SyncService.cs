using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Selytrix.Connectors.Node64;
using Selytrix.Connectors.Node64.Api;
using Selytrix.Contracts.Api;
using Selytrix.Contracts.Events;
using Selytrix.Contracts.Statistics;
using Selytrix.Core.Configuration;
using Selytrix.Core.Events;
using Selytrix.Core.Monitoring;
using Selytrix.Core.Realtime;
using Selytrix.Domain.Entities;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace Selytrix.Core.BackgroundJobs;

/// <summary>
/// Central Node64 synchronization (spec PART 6.4): the Core polls Node64 once per
/// interval for all clients – desktop clients never poll Node64 directly.
/// Persists snapshots and metrics, runs the event engine and broadcasts live updates.
/// </summary>
public sealed class Node64SyncService(
    INode64Connector connector,
    MonitoringState state,
    CoreSettingsStore settings,
    IServiceProvider services,
    ILogger<Node64SyncService> logger) : BackgroundService
{
    private readonly INode64Connector _connector = connector;
    private readonly MonitoringState _state = state;
    private readonly CoreSettingsStore _settings = settings;
    private readonly IServiceProvider _services = services;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Node64 sync service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SyncCycleAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unexpected error in sync cycle.");
            }

            var interval = TimeSpan.FromSeconds(Math.Clamp(_settings.Current.Monitor64IntervalSeconds, 10, 3600));
            try
            {
                await Task.Delay(interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task SyncCycleAsync(CancellationToken ct)
    {
        var s = _settings.Current;
        if (string.IsNullOrWhiteSpace(s.Node64BaseUrl))
        {
            return; // Node64 not configured yet (pre-onboarding).
        }

        using var scope = _services.CreateScope();
        var resources = scope.ServiceProvider.GetRequiredService<IResourceRepository>();
        var metrics = scope.ServiceProvider.GetRequiredService<IMetricRepository>();
        var events = scope.ServiceProvider.GetRequiredService<IEventRepository>();
        var engine = new EventEngine(events, scope.ServiceProvider.GetRequiredService<IHubContext<UpdatesHub>>(),
            scope.ServiceProvider.GetRequiredService<ILogger<EventEngine>>());

        var integration = await GetOrCreateIntegrationAsync(scope.ServiceProvider, s.Node64BaseUrl, ct).ConfigureAwait(false);

        // Reconfigure the connector if the base URL changed.
        if (!string.Equals(_connector.Options.BaseUrl, s.Node64BaseUrl, StringComparison.OrdinalIgnoreCase))
        {
            _connector.Options.BaseUrl = s.Node64BaseUrl;
        }

        // Healthchecks sync.
        if (s.HealthchecksEnabled)
        {
            try
            {
                var snapshot = await _connector.Healthchecks.GetSnapshotAsync(ct).ConfigureAwait(false);
                _state.SetHealthchecks(snapshot);
                await PersistHealthchecksAsync(snapshot, integration.Id, resources, metrics, ct).ConfigureAwait(false);
                await SyncHealthcheckEventsAsync(engine, snapshot, integration.Id, ct).ConfigureAwait(false);
            }
            catch (Node64ApiException ex)
            {
                _state.SetFailure("healthchecks", ex.Message);
                logger.LogWarning("Healthchecks sync failed: {Error} ({Code})", ex.Message, ex.ErrorCode);
            }
        }

        // Monitor64 sync.
        if (s.Monitor64Enabled)
        {
            try
            {
                var snapshot = await _connector.Monitor64.GetSnapshotAsync(ct).ConfigureAwait(false);
                _state.SetMonitor64(snapshot);
                await PersistMonitor64Async(snapshot, integration.Id, resources, metrics, ct).ConfigureAwait(false);
                await SyncMonitor64ProblemsAsync(engine, snapshot, integration.Id, ct).ConfigureAwait(false);
            }
            catch (Node64ApiException ex)
            {
                _state.SetFailure("monitor64", ex.Message);
                logger.LogWarning("Monitor64 sync failed: {Error} ({Code})", ex.Message, ex.ErrorCode);
            }
        }

        await BroadcastUpdatesAsync(scope, ct).ConfigureAwait(false);
        integration.LastSuccessAt = DateTimeOffset.UtcNow;
        integration.LastError = null;
    }

    private async Task<Integration> GetOrCreateIntegrationAsync(IServiceProvider provider, string baseUrl, CancellationToken ct)
    {
        var db = provider.GetRequiredService<SelytrixDbContext>();
        var integration = await db.Integrations.FirstOrDefaultAsync(i => i.Type == IntegrationType.Node64, ct).ConfigureAwait(false);
        if (integration is null)
        {
            integration = new Integration
            {
                Type = IntegrationType.Node64,
                Name = "Node64",
                BaseUrl = baseUrl,
            };
            db.Integrations.Add(integration);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        if (integration.BaseUrl != baseUrl)
        {
            integration.BaseUrl = baseUrl;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        return integration;
    }

    private async Task PersistHealthchecksAsync(
        HealthchecksSnapshot snapshot, Guid integrationId, IResourceRepository resources, IMetricRepository metrics, CancellationToken ct)
    {
        foreach (var check in snapshot.Checks)
        {
            await resources.UpsertAsync(new Resource
            {
                IntegrationId = integrationId,
                ExternalId = check.Token,
                Name = check.Name,
                ResourceType = "healthcheck",
                Status = MapStatus(check.State),
                LastSeenAt = check.LastCheckedAt,
                MetadataJson = $"{{\"group\":\"{Escape(check.Group ?? "")}\",\"type\":\"{Escape(check.Type)}\"}}",
            }, ct).ConfigureAwait(false);

            await metrics.AddHealthcheckSnapshotAsync(new HealthcheckSnapshot
            {
                ExternalCheckId = check.Token,
                Name = check.Name,
                Status = check.State,
                LatencyMs = check.LatencyMs,
                LastCheckedAt = check.LastCheckedAt,
                SampledAt = snapshot.SampledAt,
            }, ct).ConfigureAwait(false);
        }
        await resources.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task PersistMonitor64Async(
        Monitor64Snapshot snapshot, Guid integrationId, IResourceRepository resources, IMetricRepository metrics, CancellationToken ct)
    {
        foreach (var host in snapshot.Hosts)
        {
            var resource = await resources.FindByExternalIdAsync(integrationId, host.Uid, ct).ConfigureAwait(false)
                ?? new Resource { IntegrationId = integrationId, ExternalId = host.Uid, ResourceType = "monitor64.host" };
            resource.Name = host.Name;
            resource.Status = host.Up == false ? ResourceStatus.Offline : MapHostState(host);
            resource.LastSeenAt = snapshot.SampledAt;
            resource.MetadataJson = host.RawJson is { Length: < 16000 } ? host.RawJson : null;
            await resources.UpsertAsync(resource, ct).ConfigureAwait(false);

            foreach (var svc in host.Services)
            {
                if (svc.Value is not { } value) continue;
                await metrics.AddMetricsAsync(
                [
                    new MetricSnapshot
                    {
                        ResourceId = resource.Id,
                        MetricName = HostMetricName(host, svc.Name),
                        MetricValue = value,
                        Unit = svc.Unit,
                        RecordedAt = snapshot.SampledAt,
                    }
                ], ct).ConfigureAwait(false);
            }
        }
        await resources.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static string HostMetricName(NormalizedHost host, string service)
    {
        // SLYTRIX-internal metric name: host-qualified, no claims about Node64 JSON fields.
        var slug = service.ToLowerInvariant().Replace(' ', '-');
        return $"monitor64.{slug}.{host.Uid}";
    }

    private async Task SyncHealthcheckEventsAsync(EventEngine engine, HealthchecksSnapshot snapshot, Guid integrationId, CancellationToken ct)
    {
        var activeKeys = new HashSet<string>();
        foreach (var check in snapshot.Checks)
        {
            if (check.State is "DOWN" or "FLAPPING")
            {
                var key = $"hc:{check.Token}:down";
                activeKeys.Add(key);
                var sev = check.State == "DOWN" ? Severity.Critical : Severity.Warning;
                await engine.RaiseOrUpdateAsync(new EventCandidate(
                    integrationId, key, sev, "healthchecks",
                    $"{check.Name} is down",
                    check.LastReason ?? "Health check reports a failure."), ct).ConfigureAwait(false);
            }
            else if (check.State == "NOT_MONITORED")
            {
                var key = $"hc:{check.Token}:unmonitored";
                activeKeys.Add(key);
                await engine.RaiseOrUpdateAsync(new EventCandidate(
                    integrationId, key, Severity.Warning, "healthchecks",
                    $"{check.Name} is not monitored",
                    "No measuring point has delivered fresh data."), ct).ConfigureAwait(false);
            }
        }
        await engine.ResolveMissingAsync("healthchecks", activeKeys, ct).ConfigureAwait(false);
    }

    private async Task SyncMonitor64ProblemsAsync(EventEngine engine, Monitor64Snapshot snapshot, Guid integrationId, CancellationToken ct)
    {
        var activeKeys = new HashSet<string>();
        foreach (var problem in snapshot.Problems.Where(p => p.IsOpen))
        {
            var key = $"m64:{problem.Id ?? $"{problem.HostUid}/{problem.ServiceName}"}";
            activeKeys.Add(key);
            var sev = problem.Level switch
            {
                "critical" or "down" => Severity.Critical,
                "warning" => Severity.Warning,
                _ => Severity.Information,
            };
            await engine.RaiseOrUpdateAsync(new EventCandidate(
                integrationId, key, sev, "monitor64",
                problem.ServiceName is null ? $"{problem.HostName}: problem" : $"{problem.HostName}: {problem.ServiceName}",
                problem.Text), ct).ConfigureAwait(false);
        }

        // Unreachable hosts produce exactly one event (not one per service).
        foreach (var host in snapshot.Hosts.Where(h => h.Up == false))
        {
            var key = $"m64:{host.Uid}:unreachable";
            activeKeys.Add(key);
            await engine.RaiseOrUpdateAsync(new EventCandidate(
                integrationId, key, Severity.High, "monitor64",
                $"{host.Name} is unreachable",
                "The host does not answer polls."), ct).ConfigureAwait(false);
        }

        await engine.ResolveMissingAsync("monitor64", activeKeys, ct).ConfigureAwait(false);
    }

    private async Task BroadcastUpdatesAsync(IServiceScope scope, CancellationToken ct)
    {
        var statistics = new StatisticsService(_state).ComputeValues();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<UpdatesHub>>();

        try
        {
            await hub.Clients.All.SendAsync("statistics.updated",
                new StatisticsUpdatedPayload([.. statistics.Select(ToDto)]), ct).ConfigureAwait(false);

            var overview = await scope.ServiceProvider.GetRequiredService<OverviewService>().BuildAsync(ct).ConfigureAwait(false);
            await hub.Clients.All.SendAsync("overview.updated", new OverviewUpdatedPayload(overview), ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not broadcast updates over SignalR.");
        }
    }

    public static StatisticValueDto ToDto(Selytrix.Domain.Models.StatisticValue v) =>
        new(v.Id, v.Value, v.Unit, (DataFreshnessDto)(int)v.Freshness, v.UpdatedAt, v.HostResourceId, v.HostName);

    private static ResourceStatus MapStatus(string state) => state switch
    {
        "OK" => ResourceStatus.Ok,
        "DOWN" => ResourceStatus.Critical,
        "PAUSED" => ResourceStatus.Unknown,
        _ => ResourceStatus.Warning,
    };

    private static ResourceStatus MapHostState(NormalizedHost host)
    {
        var state = host.State?.ToLowerInvariant();
        return state switch
        {
            "ok" or "up" => ResourceStatus.Ok,
            "critical" => ResourceStatus.Critical,
            "warning" => ResourceStatus.Warning,
            "maintenance" => ResourceStatus.Maintenance,
            _ => ResourceStatus.Unknown,
        };
    }

    private static string Escape(string s) => s.Replace("\"", "\\\"");
}
