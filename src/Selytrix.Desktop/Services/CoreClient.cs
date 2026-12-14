using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Selytrix.Contracts.Api;
using Selytrix.Contracts.Events;
using Selytrix.Contracts.Statistics;

namespace Selytrix.Desktop.Services;

/// <summary>Exception with a user-presentable message for the onboarding/settings UI.</summary>
public class CoreConnectionException(string message, string? errorCode) : Exception(message)
{
    public string? ErrorCode { get; } = errorCode;
}

/// <summary>
/// Client for the SELYTRIX Core: REST API v1 + SignalR live updates.
/// The desktop never talks to Node64 directly – all data comes from the Core (PART 3.2).
/// </summary>
public sealed class CoreClient : IAsyncDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly DesktopSettingsStore _settings;
    private HubConnection? _hub;

    public event Action<OverviewDto>? OverviewUpdated;
    public event Action<IReadOnlyList<StatisticValueDto>>? StatisticsUpdated;
    public event Action<EventDto>? EventCreated;
    public event Action<EventDto>? EventResolved;
    public event Action<string>? ConnectionStateChanged;

    public bool IsConnected => _hub?.State == HubConnectionState.Connected;

    public CoreClient(DesktopSettingsStore settings) => _settings = settings;

    private Uri BaseUri
    {
        get
        {
            var url = _settings.Current.CoreUrl.TrimEnd('/');
            return new Uri(url + "/api/v1/");
        }
    }

    private void ApplyAuth(HttpRequestMessage request)
    {
        var token = _settings.Current.CoreToken;
        if (token.Length > 0)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    /// <summary>Checks a Core address without sending credentials (onboarding step 2).</summary>
    public static async Task<BootstrapDto> ProbeBootstrapAsync(string coreUrl, CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
            var bootstrap = await http.GetFromJsonAsync<BootstrapDto>(
                coreUrl.TrimEnd('/') + "/api/v1/bootstrap", ct).ConfigureAwait(false);
            return bootstrap ?? throw new CoreConnectionException("The Core returned an unreadable bootstrap response.", "invalid_response");
        }
        catch (HttpRequestException ex)
        {
            throw new CoreConnectionException($"SELYTRIX Core is not reachable at {coreUrl}. ({ex.Message})", "unreachable");
        }
        catch (TaskCanceledException)
        {
            throw new CoreConnectionException("SELYTRIX Core did not answer in time.", "timeout");
        }
    }

    public async Task<BootstrapDto> GetBootstrapAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, "bootstrap"));
        var bootstrap = await SendAsync<BootstrapDto>(request, ct).ConfigureAwait(false);
        return bootstrap;
    }

    public async Task<OverviewDto> GetOverviewAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, "overview"));
        return await SendAsync<OverviewDto>(request, ct).ConfigureAwait(false);
    }

    public async Task<List<StatisticValueDto>> GetStatisticsAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, "statistics"));
        return await SendAsync<List<StatisticValueDto>>(request, ct).ConfigureAwait(false);
    }

    public async Task<List<StatisticDefinitionDto>> GetStatisticsCatalogAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, "statistics/catalog"));
        return await SendAsync<List<StatisticDefinitionDto>>(request, ct).ConfigureAwait(false);
    }

    public async Task<List<EventDto>> GetEventsAsync(int take = 50, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, $"events?take={take}"));
        return await SendAsync<List<EventDto>>(request, ct).ConfigureAwait(false);
    }

    public async Task<TestNode64Result> TestNode64Async(string baseUrl, string apiKey, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(BaseUri, "setup/node64/test"))
        {
            Content = JsonContent.Create(new TestNode64Request(baseUrl, apiKey)),
        };
        return await SendAsync<TestNode64Result>(request, ct).ConfigureAwait(false);
    }

    public async Task SaveNode64Async(string baseUrl, string apiKey, bool healthchecks, bool monitor64, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(BaseUri, "setup/node64"))
        {
            Content = JsonContent.Create(new SaveNode64Request(baseUrl, apiKey, healthchecks, monitor64)),
        };
        await SendAsync<JsonDocument>(request, ct).ConfigureAwait(false);
    }

    public async Task<CoreSettingsDto> GetCoreSettingsAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, "settings"));
        return await SendAsync<CoreSettingsDto>(request, ct).ConfigureAwait(false);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken ct)
    {
        ApplyAuth(request);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new CoreConnectionException($"SELYTRIX Core is not reachable. ({ex.Message})", "unreachable");
        }
        catch (TaskCanceledException)
        {
            throw new CoreConnectionException("SELYTRIX Core did not answer in time.", "timeout");
        }

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            throw new CoreConnectionException("Access denied: the Core access token is missing or invalid.", "unauthorized");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new CoreConnectionException($"Core request failed with HTTP {(int)response.StatusCode}.", "http_error");
        }
        return (await response.Content.ReadFromJsonAsync<T>(ct).ConfigureAwait(false))
            ?? throw new CoreConnectionException("The Core returned an empty response.", "invalid_response");
    }

    /// <summary>Connects (or reconnects) to the Core SignalR hub for live updates.</summary>
    public async Task StartLiveUpdatesAsync(CancellationToken ct = default)
    {
        if (_hub is not null)
        {
            await _hub.DisposeAsync().ConfigureAwait(false);
        }

        var baseUrl = _settings.Current.CoreUrl.TrimEnd('/');
        _hub = new HubConnectionBuilder()
            .WithUrl(baseUrl + "/hubs/updates?access_token=" + Uri.EscapeDataString(_settings.Current.CoreToken))
            .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)])
            .Build();

        _hub.Closed += _ =>
        {
            ConnectionStateChanged?.Invoke("offline");
            return Task.CompletedTask;
        };
        _hub.Reconnected += _ =>
        {
            ConnectionStateChanged?.Invoke("online");
            return Task.CompletedTask;
        };

        _hub.On<OverviewUpdatedPayload>("overview.updated", p => OverviewUpdated?.Invoke(p.Overview));
        _hub.On<StatisticsUpdatedPayload>("statistics.updated", p => StatisticsUpdated?.Invoke(p.Values));
        _hub.On<EventCreatedPayload>("event.created", p => EventCreated?.Invoke(p.Event));
        _hub.On<EventResolvedPayload>("event.resolved", p => EventResolved?.Invoke(p.Event));

        _hub.Reconnecting += _ =>
        {
            ConnectionStateChanged?.Invoke("reconnecting");
            return Task.CompletedTask;
        };

        try
        {
            await _hub.StartAsync(ct).ConfigureAwait(false);
            ConnectionStateChanged?.Invoke("online");
        }
        catch (Exception)
        {
            ConnectionStateChanged?.Invoke("offline");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_hub is not null)
        {
            await _hub.DisposeAsync().ConfigureAwait(false);
        }
        _http.Dispose();
    }
}
