using Selytrix.Connectors.Node64.Healthchecks;
using Xunit;
using HealthchecksMapper = Selytrix.Connectors.Node64.Healthchecks.HealthchecksMapper;

namespace Connector.Tests;

/// <summary>Mapping tests based on the documented Node64 health checks API (PART 17).</summary>
public class HealthchecksMappingTests
{
    [Fact]
    public void MapChecks_ParsesDocumentedFields()
    {
        const string json = """
        [
          {
            "token": "abcd1234abcd1234abcd1234abcd1234",
            "name": "Nextcloud",
            "type": "keyword",
            "target": "https://cloud.example.com/status.php",
            "group": "Webdienste",
            "tags": ["cloud"],
            "paused": false,
            "interval_seconds": 60,
            "state": "OK",
            "latency_ms": 142.5,
            "last_checked_at": "2026-12-14T10:00:00Z"
          },
          {
            "token": "efef5678efef5678efef5678efef5678",
            "name": "Backup-Job",
            "type": "push",
            "params": { "period_seconds": 86400, "grace_seconds": 3600 },
            "state": "down",
            "reason": "Push missing"
          }
        ]
        """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);

        var checks = HealthchecksMapper.MapChecks(doc.RootElement);

        Assert.Equal(2, checks.Count);
        Assert.Equal("abcd1234abcd1234abcd1234abcd1234", checks[0].Token);
        Assert.Equal("Nextcloud", checks[0].Name);
        Assert.Equal("keyword", checks[0].Type);
        Assert.Equal("Webdienste", checks[0].Group);
        Assert.Equal(["cloud"], checks[0].Tags);
        Assert.Equal("OK", checks[0].State);
        Assert.Equal(142.5, checks[0].LatencyMs);
        Assert.NotNull(checks[0].LastCheckedAt);

        Assert.Equal("DOWN", checks[1].State);
        Assert.Equal("Push missing", checks[1].LastReason);
    }

    [Fact]
    public void MapChecks_ToleratesStateObjectAndUnchecked()
    {
        const string json = """
        [
          { "token": "t1", "name": "Host", "state": { "state": "Down", "unchecked": false } },
          { "token": "t2", "name": "Host2", "state": { "unchecked": true } }
        ]
        """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);

        var checks = HealthchecksMapper.MapChecks(doc.RootElement);

        Assert.Equal("DOWN", checks[0].State);
        Assert.Equal("NOT_MONITORED", checks[1].State);
    }

    [Theory]
    [InlineData("ok", "OK")]
    [InlineData("Down", "DOWN")]
    [InlineData("stabilizing", "STABILIZING")]
    [InlineData("partially down", "PARTIALLY_DOWN")]
    [InlineData("not monitored", "NOT_MONITORED")]
    [InlineData("paused", "PAUSED")]
    public void NormalizeState_MapsDocumentedStates(string raw, string expected)
    {
        Assert.Equal(expected, HealthchecksMapper.NormalizeState(raw));
    }

    [Fact]
    public void MapIncidents_OpenIncidentWithoutEndStaysOpen()
    {
        const string json = """
        [ { "id": "7", "check_token": "t1", "check_name": "SSO", "state": "down",
            "reason": "timeout", "started_at": "2026-12-14T09:00:00Z" } ]
        """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);

        var incidents = HealthchecksMapper.MapIncidents(doc.RootElement);

        var incident = incidents.Single();
        Assert.True(incident.IsOpen);
        Assert.Equal("t1", incident.CheckToken);
        Assert.Equal("timeout", incident.Reason);
        Assert.NotNull(incident.StartedAt);
    }

    [Fact]
    public void MapStats_UnwrapsEnvelope()
    {
        const string json = """
        { "data": { "availability": 99.4, "latency_avg": 120, "latency_min": 80, "latency_max": 300 } }
        """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);

        var stats = HealthchecksMapper.MapStats("tok", doc.RootElement);

        Assert.NotNull(stats);
        Assert.Equal(99.4, stats!.AvailabilityPercent);
        Assert.Equal(120, stats.LatencyAvgMs);
    }

    [Fact]
    public void SeverityForState_MapsCriticalAndWarning()
    {
        Assert.Equal(HealthchecksMapper.DomainSeverity.Critical, HealthchecksMapper.SeverityForState("DOWN"));
        Assert.Equal(HealthchecksMapper.DomainSeverity.Warning, HealthchecksMapper.SeverityForState("NOT_MONITORED"));
        Assert.Equal(HealthchecksMapper.DomainSeverity.Information, HealthchecksMapper.SeverityForState("OK"));
    }
}
