using Selytrix.Connectors.Node64.Monitor64;
using Xunit;

namespace Connector.Tests;

/// <summary>Monitor64 metric and problem mapping tests (PART 17).</summary>
public class Monitor64MappingTests
{
    [Fact]
    public void MapHosts_ExtractsHostsAndServices()
    {
        const string json = """
        [
          {
            "uid": "h-1",
            "name": "nas01",
            "group": "Storage",
            "state": "ok",
            "up": true,
            "services": [
              { "name": "CPU", "state": "ok", "value": 34, "unit": "%" },
              { "name": "RAM", "state": "ok", "value": 61, "unit": "%" },
              { "name": "Filesystem /", "state": "warning", "value": 82, "unit": "%" },
              { "name": "Updates", "state": "ok", "value": 3 }
            ]
          },
          { "uid": "h-2", "name": "router", "state": "unknown", "up": false }
        ]
        """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);

        var hosts = Monitor64Mapper.MapHosts(doc.RootElement);

        Assert.Equal(2, hosts.Count);
        Assert.Equal("nas01", hosts[0].Name);
        Assert.True(hosts[0].Up);
        Assert.Equal(4, hosts[0].Services.Count);
        Assert.Equal(34, hosts[0].Services[0].Value);
        Assert.Equal("%", hosts[0].Services[0].Unit);
        Assert.False(hosts[1].Up);
    }

    [Fact]
    public void MapProblems_KeepsOpenState()
    {
        const string json = """
        [
          { "id": "p1", "host_uid": "h-1", "host_name": "nas01", "service": "Filesystem /",
            "level": "warning", "text": "82% used", "opened_at": "2026-12-14T08:00:00Z" },
          { "id": "p2", "host_uid": "h-2", "service": "CPU", "level": "critical",
            "resolved_at": "2026-12-14T09:30:00Z" }
        ]
        """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);

        var problems = Monitor64Mapper.MapProblems(doc.RootElement);

        Assert.Equal(2, problems.Count);
        Assert.True(problems[0].IsOpen);
        Assert.Equal("warning", problems[0].Level);
        Assert.False(problems[1].IsOpen);
    }

    [Fact]
    public void ComputeAverages_SkipsHostsWithoutMetrics()
    {
        // Monitor64 must not force a CPU statistic when a host does not deliver it (PART 4.4).
        var snapshot = new Selytrix.Connectors.Node64.Models.Monitor64Snapshot(
            Hosts:
            [
                Host("h1", Services(("CPU", 50.0, "%"), ("RAM", 40.0, "%"))),
                Host("h2", Services(("CPU", 30.0, "%"))),
                Host("h3", Services(("Temperature", 41.0, "°C"))),
            ],
            Problems: [], Maintenance: [], SampledAt: DateTimeOffset.UtcNow);

        var (cpu, ram, storage) = Selytrix.Core.Monitoring.StatisticsService.ComputeAverages(snapshot);

        Assert.Equal(40.0, cpu);
        Assert.Equal(40.0, ram);
        Assert.Null(storage);
    }

    private static Selytrix.Connectors.Node64.Models.NormalizedHost Host(
        string uid, params Selytrix.Connectors.Node64.Models.NormalizedService[] services) =>
        new(uid, uid, null, "ok", true, services, null);

    private static Selytrix.Connectors.Node64.Models.NormalizedService[] Services(
        params (string Name, double Value, string Unit)[] defs) =>
        [.. defs.Select(d => new Selytrix.Connectors.Node64.Models.NormalizedService(d.Name, "ok", d.Value, d.Unit, null))];
}
