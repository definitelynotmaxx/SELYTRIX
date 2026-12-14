using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Selytrix.Connectors.Node64.Api;
using Selytrix.Connectors.Node64.Healthchecks;
using Selytrix.Connectors.Node64.Monitor64;

namespace Selytrix.Connectors.Node64;

/// <summary>Facade over one Node64 installation: connection testing plus the two module connectors.</summary>
public interface INode64Connector
{
    Node64ClientOptions Options { get; }
    IHealthchecksConnector Healthchecks { get; }
    IMonitor64Connector Monitor64 { get; }
    Node64ConnectionInfo? LastConnectionInfo { get; }

    /// <summary>Runs the full connection test from onboarding step 3 and returns connection facts.</summary>
    Task<Node64ConnectionInfo> TestConnectionAsync(string? apiKeyOverride = null, CancellationToken ct = default);

    /// <summary>Applies new connection settings (URL/key/fingerprint) at runtime.</summary>
    void UpdateOptions(Node64ClientOptions options);
}

public sealed class Node64Connector : INode64Connector, IDisposable
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly Node64ClientOptions _options;
    private Node64Transport? _transport;
    private HealthchecksConnector? _healthchecks;
    private Monitor64Connector? _monitor64;

    public Node64Connector(Node64ClientOptions options, ILoggerFactory loggerFactory)
    {
        _options = options;
        _loggerFactory = loggerFactory;
        Rebuild();
    }

    public Node64ClientOptions Options => _options;
    public IHealthchecksConnector Healthchecks => _healthchecks ?? throw new InvalidOperationException("Connector not initialized.");
    public IMonitor64Connector Monitor64 => _monitor64 ?? throw new InvalidOperationException("Connector not initialized.");
    public Node64ConnectionInfo? LastConnectionInfo { get; private set; }

    private void Rebuild()
    {
        _transport?.Dispose();
        var logger = _loggerFactory.CreateLogger("Selytrix.Connectors.Node64");
        _transport = new Node64Transport(_options, logger);
        _healthchecks = new HealthchecksConnector(_transport);
        _monitor64 = new Monitor64Connector(_transport);
    }

    public void UpdateOptions(Node64ClientOptions options)
    {
        _options.BaseUrl = options.BaseUrl;
        _options.ApiKey = options.ApiKey;
        _options.CertificateFingerprint = options.CertificateFingerprint;
        Rebuild();
    }

    public async Task<Node64ConnectionInfo> TestConnectionAsync(string? apiKeyOverride = null, CancellationToken ct = default)
    {
        var warnings = new List<string>();
        if (_options.IsHttp)
        {
            warnings.Add("Plain HTTP is used. The API key is transmitted unencrypted inside your network; HTTPS is strongly preferred.");
        }

        // 1+2: reach node and its health endpoint (no auth needed).
        var (healthStatus, healthBody) = await _transport!.GetRawAsync("health", ct).ConfigureAwait(false);
        if (healthStatus != HttpStatusCode.OK)
        {
            throw new Node64ApiException(Node64ErrorCode.NetworkError, $"Node64 health endpoint returned HTTP {(int)healthStatus}.");
        }

        string? version = null;
        try
        {
            using var healthDoc = JsonDocument.Parse(healthBody);
            version = Mapping.JsonTolerant.Str(healthDoc.RootElement, "version");
        }
        catch (JsonException)
        {
        }

        // 3: authentication – call an authenticated endpoint.
        await _transport.GetJsonAsync("modules", ct).ConfigureAwait(false);

        // 4: load and evaluate the OpenAPI description.
        var analyzer = new Node64OpenApiAnalyzer(_loggerFactory.CreateLogger<Node64OpenApiAnalyzer>());
        var evaluation = await analyzer.EvaluateAsync(_transport, ct).ConfigureAwait(false);
        if (evaluation.InfoVersion is not null && version is null)
        {
            version = evaluation.InfoVersion;
        }
        warnings.AddRange(evaluation.Warnings);

        // 5+6+7: module availability. /api/modules returns each module with enabled/running state.
        var (enabledModules, healthchecksEnabled, monitor64Enabled) = await ReadModulesAsync(ct).ConfigureAwait(false);
        if (!healthchecksEnabled)
        {
            warnings.Add("MODULE NOT ENABLED: the Node64 module 'healthchecks' is disabled. Enable it in Node64 (Settings → Modules).");
        }
        if (!monitor64Enabled)
        {
            warnings.Add("MODULE NOT ENABLED: the Node64 module 'monitor64' is disabled. Enable it in Node64 (Settings → Modules).");
        }

        var info = new Node64ConnectionInfo(
            Node64Version: version,
            HealthchecksEnabled: healthchecksEnabled,
            Monitor64Enabled: monitor64Enabled,
            EnabledModules: enabledModules,
            DetectedEndpoints: evaluation.AllPaths,
            OpenApiFetchedAt: DateTimeOffset.UtcNow,
            UsesHttp: _options.IsHttp,
            Warnings: warnings);

        LastConnectionInfo = info;
        return info;
    }

    private async Task<(IReadOnlyList<string> Modules, bool Healthchecks, bool Monitor64)> ReadModulesAsync(CancellationToken ct)
    {
        var names = new List<string>();
        var healthchecks = false;
        var monitor64 = false;
        try
        {
            var root = await _transport!.GetJsonAsync("modules", ct).ConfigureAwait(false);
            foreach (var e in Mapping.JsonTolerant.Items(root))
            {
                var name = Mapping.JsonTolerant.Str(e, "name", "module", "id");
                if (name is null) continue;
                var enabled = Mapping.JsonTolerant.Bool(e, "enabled", "active") ?? true;
                if (enabled) names.Add(name);
                if (name.Contains("health", StringComparison.OrdinalIgnoreCase) && enabled) healthchecks = true;
                if (name.Contains("monitor", StringComparison.OrdinalIgnoreCase) && enabled) monitor64 = true;
            }
        }
        catch (Node64ApiException)
        {
            // /api/modules missing in an older version: fall back to probing documented endpoints.
            healthchecks = await ProbeAsync("checks", ct).ConfigureAwait(false);
            monitor64 = await ProbeAsync("monitor64/overview", ct).ConfigureAwait(false);
            if (healthchecks) names.Add("healthchecks");
            if (monitor64) names.Add("monitor64");
        }
        return (names, healthchecks, monitor64);
    }

    private async Task<bool> ProbeAsync(string path, CancellationToken ct)
    {
        try
        {
            await _transport!.GetJsonAsync(path, ct).ConfigureAwait(false);
            return true;
        }
        catch (Node64ApiException ex) when (ex.ErrorCode == Node64ErrorCode.NotFoundOrModuleDisabled)
        {
            return false;
        }
    }

    public void Dispose() => _transport?.Dispose();
}
