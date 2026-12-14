using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Selytrix.Contracts.Api;
using Selytrix.Contracts.Events;
using Selytrix.Contracts.Statistics;
using Selytrix.Core.BackgroundJobs;
using Selytrix.Core.Configuration;
using Selytrix.Core.Events;
using Selytrix.Core.Monitoring;
using Selytrix.Core.Realtime;
using Selytrix.Core.Security;
using Selytrix.Domain.Entities;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Interfaces;
using Selytrix.Infrastructure.Encryption;
using Selytrix.Infrastructure.Persistence;
using Selytrix.Connectors;
using Selytrix.Connectors.Node64;
using Selytrix.Connectors.Node64.Api;

var version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

var dataDirectory = Environment.GetEnvironmentVariable("SELYTRIX_DATA_DIR") ?? "data";
dataDirectory = Path.GetFullPath(dataDirectory);
Directory.CreateDirectory(dataDirectory);

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(
    string.Equals(Environment.GetEnvironmentVariable("SELYTRIX_LOG_LEVEL"), "Debug", StringComparison.OrdinalIgnoreCase)
        ? LogLevel.Debug : LogLevel.Information);

// ---- DI ------------------------------------------------------------------
builder.Services.AddSingleton(new CoreSettingsStore(dataDirectory));
builder.Services.AddSingleton(sp => new MasterKeyProvider(
    sp.GetRequiredService<ILogger<MasterKeyProvider>>(), dataDirectory));
builder.Services.AddSingleton<IMasterKeyProvider>(sp => sp.GetRequiredService<MasterKeyProvider>());
builder.Services.AddSingleton<ISecretProtector, AesGcmSecretProtector>();
builder.Services.AddSingleton(sp => new CoreAccessToken(
    sp.GetRequiredService<ILogger<CoreAccessToken>>(), dataDirectory));
builder.Services.AddSingleton<MonitoringState>();
builder.Services.AddSingleton<StatisticsService>();
builder.Services.AddScoped<OverviewService>(); // uses the scoped event repository
builder.Services.AddCoreAuth();

builder.Services.AddDbContext<SelytrixDbContext>(options =>
    options.UseSqlite($"Data Source={Path.Combine(dataDirectory, "selytrix.db")}"));

builder.Services.AddScoped<IEventRepository, EfEventRepository>();
builder.Services.AddScoped<IResourceRepository, EfResourceRepository>();
builder.Services.AddScoped<IMetricRepository, EfMetricRepository>();

builder.Services.AddSelytrixConnectors();
builder.Services.AddSignalR(options => options.EnableDetailedErrors = false);
builder.Services.AddHostedService<Node64SyncService>();
builder.Services.AddSingleton(sp => new MdnsAnnouncer(
    sp.GetRequiredService<ILogger<MdnsAnnouncer>>(),
    int.TryParse(Environment.GetEnvironmentVariable("SELYTRIX_PORT"), out var p) ? p : 8090,
    version));
builder.Services.AddHostedService(sp => sp.GetRequiredService<MdnsAnnouncer>());

// Applies the stored Node64 configuration (incl. decrypted API key) to the connector at startup.
builder.Services.AddHostedService<Node64BootstrapApplier>();

var app = builder.Build();

// ---- Database migration on startup ---------------------------------------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SelytrixDbContext>();
    db.Database.Migrate();
}

// ---- Endpoint helpers ----------------------------------------------------
IResult Fail(Node64ErrorCode code, string detail) =>
    Results.Json(new ApiErrorDto(MapError(code), code.ToString(), detail), statusCode: Status502(code));

static int Status502(Node64ErrorCode code) => code switch
{
    Node64ErrorCode.InvalidApiKey => StatusCodes.Status502BadGateway,
    _ => StatusCodes.Status502BadGateway,
};

static string MapError(Node64ErrorCode code) => code switch
{
    Node64ErrorCode.InvalidApiKey => "node64_auth_failed",
    Node64ErrorCode.Forbidden => "node64_forbidden",
    Node64ErrorCode.NotFoundOrModuleDisabled => "module_not_enabled",
    Node64ErrorCode.RateLimited => "node64_rate_limited",
    Node64ErrorCode.ServerError => "node64_error",
    Node64ErrorCode.Timeout => "node64_unreachable",
    Node64ErrorCode.NetworkError => "node64_unreachable",
    _ => "node64_invalid_response",
};

// ---- Public endpoints (no secrets, minimal information) -------------------
app.MapGet("/health", () => Results.Json(new { status = "ok", version, time = DateTimeOffset.UtcNow }))
   .WithName("Health");

app.MapGet("/api/v1/version", () => Results.Json(
    new VersionDto("SELYTRIX Core", version, "v1", typeof(Program).Assembly.GetName().Version?.Revision.ToString() ?? "0",
        System.Reflection.Assembly.GetExecutingAssembly().Location is { Length: > 0 } p ? File.GetLastWriteTimeUtc(p) : DateTimeOffset.UtcNow)))
   .WithName("Version");

// Bootstrap: lets the desktop verify the Core before any credentials are sent (PART 5.2).
app.MapGet("/api/v1/bootstrap", async (CoreSettingsStore settings, MonitoringState state) =>
{
    var s = settings.Current;
    var modules = new List<ModuleStatusDto>
    {
        new("healthchecks", s.HealthchecksEnabled, s.HealthchecksEnabled, null),
        new("monitor64", s.Monitor64Enabled, s.Monitor64Enabled, null),
    };
    var configured = !string.IsNullOrWhiteSpace(s.Node64BaseUrl);
    return Results.Json(new BootstrapDto(
        Product: "SELYTRIX Core",
        Version: version,
        ApiVersion: "v1",
        ServerTimeUtc: DateTimeOffset.UtcNow,
        Modules: modules,
        RequiresAuthentication: true,
        CoreName: s.CoreName)
        with { }, statusCode: 200);
});

// ---- Authenticated endpoints ----------------------------------------------
var api = app.MapGroup("/api/v1").RequireAuthorization();

api.MapGet("/overview", async (OverviewService overview, CancellationToken ct) =>
    Results.Json(await overview.BuildAsync(ct)));

api.MapGet("/statistics/catalog", (StatisticsService statistics) => Results.Json(
    statistics.BuildCatalog().Select(s => new StatisticDefinitionDto(
        s.Id, s.DisplayName, s.Category, s.Unit, s.Source, s.SupportsHostAssignment, s.Description)).ToList()));

api.MapGet("/statistics", (StatisticsService statistics) => Results.Json(
    statistics.ComputeValues().Select(Node64SyncService.ToDto).ToList()));

api.MapGet("/events", async (IEventRepository events, int skip = 0, int take = 50, string? status = null, string? severity = null, CancellationToken ct = default) =>
{
    var parsedStatus = Enum.TryParse<EventStatus>(status, true, out var st) ? st : (EventStatus?)null;
    var parsedSeverity = Enum.TryParse<Severity>(severity, true, out var sev) ? sev : (Severity?)null;
    var list = await events.QueryAsync(new EventQuery(skip, Math.Clamp(take, 1, 500), parsedStatus, parsedSeverity, null, null, false), ct);
    return Results.Json(list.Select(e => EventEngine.ToDto(e)).ToList());
});

api.MapGet("/events/{id:guid}", async (Guid id, IEventRepository events, CancellationToken ct) =>
{
    var evt = await events.GetAsync(id, ct);
    if (evt is null) return Results.NotFound(new ApiErrorDto("event_not_found"));
    var history = await events.GetHistoryAsync(id, ct);
    return Results.Json(new
    {
        @event = EventEngine.ToDto(evt),
        history = history.Select(h => new { h.Id, h.PreviousStatus, h.NewStatus, h.ChangedAt, h.Reason }).ToList(),
    });
});

api.MapPost("/events/{id:guid}/acknowledge", async (Guid id, IEventRepository events, CancellationToken ct) =>
{
    var evt = await events.GetAsync(id, ct);
    if (evt is null) return Results.NotFound(new ApiErrorDto("event_not_found"));
    if (evt.Status == EventStatus.Resolved) return Results.BadRequest(new ApiErrorDto("event_already_resolved"));
    evt.Status = EventStatus.Acknowledged;
    evt.AcknowledgedAt = DateTimeOffset.UtcNow;
    await events.AddHistoryAsync(new EventHistoryEntry
    {
        EventId = evt.Id,
        PreviousStatus = EventStatus.Open,
        NewStatus = EventStatus.Acknowledged,
        ChangedAt = DateTimeOffset.UtcNow,
        Reason = "Acknowledged by client",
    }, ct);
    await events.SaveChangesAsync(ct);
    return Results.Json(EventEngine.ToDto(evt));
});

api.MapGet("/resources", async (IResourceRepository resources, string? type = null, CancellationToken ct = default) =>
{
    var list = await resources.ListAsync(type, ct);
    return Results.Json(new ResourcesDto(list.Count,
        [.. list.Select(r => new ResourceDto(r.Id, r.ExternalId, r.Name, r.ResourceType, r.Status.ToString(), r.LastSeenAt, null))]));
});

api.MapGet("/integrations", async (SelytrixDbContext db, CancellationToken ct) =>
{
    var list = await db.Integrations.AsNoTracking().ToListAsync(ct);
    return Results.Json(list.Select(i => new IntegrationStatusDto(i.Id, i.Type.ToString(), i.Name, i.BaseUrl, i.Enabled, i.LastSuccessAt, i.LastError)).ToList());
});

api.MapGet("/integrations/node64/status", (MonitoringState state, CoreSettingsStore settings) =>
{
    var info = state.ConnectionInfo;
    return Results.Json(new Node64StatusDto(
        Freshness: (DataFreshnessDto)(int)state.HealthchecksHealth.Freshness,
        Node64Version: info?.Node64Version,
        BaseUrl: settings.Current.Node64BaseUrl ?? string.Empty,
        HealthchecksEnabled: info?.HealthchecksEnabled ?? settings.Current.HealthchecksEnabled,
        Monitor64Enabled: info?.Monitor64Enabled ?? settings.Current.Monitor64Enabled,
        LastSuccessAt: state.HealthchecksHealth.LastSuccessAt,
        LastError: state.HealthchecksHealth.LastError ?? state.Monitor64Health.LastError,
        OpenApiFetchedAt: info?.OpenApiFetchedAt.ToString("o"),
        DetectedEndpoints: info?.DetectedEndpoints ?? []));
});

api.MapGet("/settings", (CoreSettingsStore settings) => Results.Json(new CoreSettingsDto(
    settings.Current.HealthchecksIntervalSeconds,
    settings.Current.Monitor64IntervalSeconds,
    settings.Current.EventsIntervalSeconds,
    settings.Current.CoreName)));

api.MapPut("/settings", (UpdateCoreSettingsRequest request, CoreSettingsStore settings) =>
{
    if (request.HealthchecksIntervalSeconds is { } h && h is < 10 or > 3600)
        return Results.BadRequest(new ApiErrorDto("invalid_interval", Detail: "Healthchecks interval must be between 10 and 3600 seconds."));
    if (request.Monitor64IntervalSeconds is { } m && m is < 10 or > 3600)
        return Results.BadRequest(new ApiErrorDto("invalid_interval", Detail: "Monitor64 interval must be between 10 and 3600 seconds."));
    if (request.EventsIntervalSeconds is { } e && e is < 10 or > 3600)
        return Results.BadRequest(new ApiErrorDto("invalid_interval", Detail: "Events interval must be between 10 and 3600 seconds."));

    var s = settings.Current;
    if (request.HealthchecksIntervalSeconds is { } hv) s.HealthchecksIntervalSeconds = hv;
    if (request.Monitor64IntervalSeconds is { } mv) s.Monitor64IntervalSeconds = mv;
    if (request.EventsIntervalSeconds is { } ev) s.EventsIntervalSeconds = ev;
    if (!string.IsNullOrWhiteSpace(request.CoreName)) s.CoreName = request.CoreName.Trim();
    settings.Save();
    return Results.NoContent();
});

// ---- Node64 setup ----------------------------------------------------------
api.MapPost("/setup/node64/test", async (TestNode64Request request, INode64Connector connector, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.BaseUrl))
        return Results.BadRequest(new ApiErrorDto("invalid_request", Detail: "BaseUrl is required."));

    if (!Uri.TryCreate(request.BaseUrl.Trim(), UriKind.Absolute, out var uri) ||
        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        return Results.BadRequest(new ApiErrorDto("invalid_url", Detail: "Provide an absolute http(s) URL, e.g. http://node64.lan:8080"));

    var apiKey = request.ReplaceApiKey ? request.ApiKey?.Trim() : (request.ApiKey?.Trim() is { Length: > 0 } k ? k : connector.Options.ApiKey);
    if (string.IsNullOrWhiteSpace(apiKey))
        return Results.BadRequest(new ApiErrorDto("missing_api_key", Detail: "An API key is required for the connection test."));

    var previousUrl = connector.Options.BaseUrl;
    var previousKey = connector.Options.ApiKey;
    try
    {
        connector.UpdateOptions(new Node64ClientOptions
        {
            BaseUrl = request.BaseUrl.Trim().TrimEnd('/'),
            ApiKey = apiKey,
            CertificateFingerprint = connector.Options.CertificateFingerprint,
        });
        var info = await connector.TestConnectionAsync(ct: ct);
        return Results.Json(new TestNode64Result(
            Success: true,
            Error: null,
            ErrorCode: null,
            Node64Version: info.Node64Version,
            DetectedModules: info.EnabledModules,
            HttpWarning: info.UsesHttp,
            CertificateFingerprint: null,
            Warnings: info.Warnings));
    }
    catch (Node64ApiException ex)
    {
        return Results.Json(new TestNode64Result(
            Success: false, Error: ex.Message, ErrorCode: ex.ErrorCode.ToString(),
            Node64Version: null, DetectedModules: [], HttpWarning: request.BaseUrl.StartsWith("http://"),
            CertificateFingerprint: null, Warnings: []), statusCode: 200);
    }
    finally
    {
        connector.UpdateOptions(new Node64ClientOptions { BaseUrl = previousUrl, ApiKey = previousKey });
    }
});

api.MapPut("/setup/node64", async (SaveNode64Request request, CoreSettingsStore settings, ISecretProtector protector, INode64Connector connector, SelytrixDbContext db, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.BaseUrl) ||
        !Uri.TryCreate(request.BaseUrl.Trim(), UriKind.Absolute, out var uri) ||
        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        return Results.BadRequest(new ApiErrorDto("invalid_url"));

    var s = settings.Current;
    s.Node64BaseUrl = request.BaseUrl.Trim().TrimEnd('/');
    s.HealthchecksEnabled = request.HealthchecksEnabled;
    s.Monitor64Enabled = request.Monitor64Enabled;
    settings.Save();

    var integration = await db.Integrations.FirstOrDefaultAsync(i => i.Type == IntegrationType.Node64, ct);
    if (integration is null)
    {
        integration = new Integration { Type = IntegrationType.Node64, Name = "Node64", BaseUrl = s.Node64BaseUrl };
        db.Integrations.Add(integration);
    }
    integration.BaseUrl = s.Node64BaseUrl;
    integration.UpdatedAt = DateTimeOffset.UtcNow;
    if (!string.IsNullOrWhiteSpace(request.ApiKey))
    {
        integration.SecretReference = protector.Protect(request.ApiKey.Trim());
    }
    await db.SaveChangesAsync(ct);

    connector.UpdateOptions(new Node64ClientOptions
    {
        BaseUrl = s.Node64BaseUrl,
        ApiKey = string.IsNullOrWhiteSpace(request.ApiKey) ? connector.Options.ApiKey : request.ApiKey.Trim(),
    });

    return Results.NoContent();
});

// ---- SignalR ---------------------------------------------------------------
app.MapHub<UpdatesHub>("/hubs/updates");

// Hub token enforcement: SignalR clients pass the Core token as access_token query parameter.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/hubs"))
    {
        var token = context.Request.Query["access_token"].ToString();
        var expected = context.RequestServices.GetRequiredService<CoreAccessToken>().GetToken();
        if (!string.Equals(token, expected, StringComparison.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }
    await next();
});

app.UseAuthentication();
app.UseAuthorization();

app.Logger.LogInformation("SELYTRIX Core {Version} starting. Data directory: {Data}", version, dataDirectory);

// Eagerly materialize the master key (data/master.key) and the client access token
// (data/access-token.txt) on first start, so both files exist right after deployment
// without any manual setup.
_ = app.Services.GetRequiredService<IMasterKeyProvider>().GetMasterKey();
_ = app.Services.GetRequiredService<CoreAccessToken>().GetToken();

app.Run();

/// <summary>Applies persisted Node64 configuration to the connector when the Core starts.</summary>
internal sealed class Node64BootstrapApplier(
    INode64Connector connector,
    CoreSettingsStore settings,
    IServiceScopeFactory scopeFactory,
    ISecretProtector protector,
    ILogger<Node64BootstrapApplier> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SelytrixDbContext>();
            var s = settings.Current;
            if (string.IsNullOrWhiteSpace(s.Node64BaseUrl)) return;

            var integration = await db.Integrations.FirstOrDefaultAsync(i => i.Type == IntegrationType.Node64, stoppingToken);
            var apiKey = integration?.SecretReference is { Length: > 0 } reference ? protector.Unprotect(reference) : null;
            if (apiKey is null)
            {
                logger.LogWarning("Node64 is configured but no API key is stored yet. Complete onboarding to connect.");
                return;
            }
            connector.UpdateOptions(new Node64ClientOptions { BaseUrl = s.Node64BaseUrl, ApiKey = apiKey });
            logger.LogInformation("Node64 connector configured from stored settings.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to apply stored Node64 configuration.");
        }
    }
}
