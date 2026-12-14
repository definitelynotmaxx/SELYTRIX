using System.Text.Json;
using Microsoft.Extensions.Logging;
using Selytrix.Connectors.Node64.Api;

namespace Selytrix.Connectors.Node64;

/// <summary>
/// Fetches and evaluates the Node64 OpenAPI description (OpenAPI 3.1 at <c>/api/openapi.json</c>)
/// during connection setup (spec PART 4.2). Determines the Node64 version, which modules are
/// enabled and which of the SELYTRIX-required endpoints actually exist.
/// SELYTRIX never invents endpoints: anything missing is reported, not guessed.
/// </summary>
public sealed class Node64OpenApiAnalyzer
{
    private static readonly string[] RequiredHealthchecksPaths =
    [
        "/api/checks",
        "/api/events",
        "/api/incidents",
        "/api/maintenance",
        "/api/check-types",
    ];

    private static readonly string[] RequiredMonitor64Paths =
    [
        "/api/monitor64/overview",
        "/api/monitor64/hosts",
        "/api/monitor64/problems",
        "/api/monitor64/maintenance",
        "/api/monitor64/series",
    ];

    private readonly ILogger _logger;

    public Node64OpenApiAnalyzer(ILogger logger) => _logger = logger;

    /// <summary>Result of evaluating an OpenAPI document against SELYTRIX's requirements.</summary>
    public sealed record OpenApiEvaluation(
        string? InfoVersion,
        string? Title,
        IReadOnlyList<string> AllPaths,
        IReadOnlyList<string> HealthchecksPathsPresent,
        IReadOnlyList<string> Monitor64PathsPresent,
        IReadOnlyList<string> MissingPaths,
        IReadOnlyList<string> Warnings);

    /// <summary>Fetches <c>/api/openapi.json</c> and evaluates it.</summary>
    public async Task<OpenApiEvaluation> EvaluateAsync(Node64Transport transport, CancellationToken ct = default)
    {
        var (status, body) = await transport.GetRawAsync("openapi.json", ct).ConfigureAwait(false);
        if (status != System.Net.HttpStatusCode.OK)
        {
            throw new Node64ApiException(
                Node64ErrorCode.InvalidResponse,
                "The Node64 installation did not provide /api/openapi.json (HTTP " + (int)status + ").");
        }

        return Evaluate(body);
    }

    /// <summary>Parses and evaluates an OpenAPI JSON document.</summary>
    public OpenApiEvaluation Evaluate(string openApiJson)
    {
        using var doc = JsonDocument.Parse(openApiJson);
        var root = doc.RootElement;

        var title = default(string);
        var infoVersion = default(string);
        if (root.TryGetProperty("info", out var info))
        {
            title = Mapping.JsonTolerant.Str(info, "title");
            infoVersion = Mapping.JsonTolerant.Str(info, "version");
        }

        var allPaths = new List<string>();
        if (root.TryGetProperty("paths", out var paths) && paths.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in paths.EnumerateObject())
            {
                allPaths.Add(p.Name);
            }
        }

        var warnings = new List<string>();
        var hc = RequiredHealthchecksPaths.Where(p => ContainsPath(allPaths, p)).ToList();
        var m64 = RequiredMonitor64Paths.Where(p => ContainsPath(allPaths, p)).ToList();

        var missing = new List<string>();
        // Monitor64 exists from Node64 1.5.2; a fully absent monitor64 area is not an error
        // but is reported so the UI can show "MODULE NOT ENABLED".
        if (m64.Count == 0)
        {
            warnings.Add("No Monitor64 endpoints found in the OpenAPI description (module may be disabled or too old).");
        }
        if (hc.Count == 0)
        {
            warnings.Add("No health checks endpoints found in the OpenAPI description (module may be disabled).");
        }
        foreach (var p in RequiredHealthchecksPaths.Concat(RequiredMonitor64Paths))
        {
            if (!ContainsPath(allPaths, p)) missing.Add(p);
        }

        _logger.LogInformation(
            "Node64 OpenAPI evaluated: title={Title}, version={Version}, paths={Paths}, healthchecks={HC}, monitor64={M64}",
            title, infoVersion, allPaths.Count, hc.Count, m64.Count);

        return new OpenApiEvaluation(infoVersion, title, allPaths, hc, m64, missing, warnings);
    }

    /// <summary>Path matching tolerates parameterized variants, e.g. /api/checks/{token} vs /api/checks/{token}/stats.</summary>
    private static bool ContainsPath(List<string> paths, string required)
    {
        // Exact or prefix match (a parameterized sub-path of a required base path).
        return paths.Any(p =>
            string.Equals(p, required, StringComparison.OrdinalIgnoreCase) ||
            p.StartsWith(required + "/", StringComparison.OrdinalIgnoreCase) ||
            required.StartsWith(p + "/{", StringComparison.OrdinalIgnoreCase) && false); // base path listed alone
    }
}
