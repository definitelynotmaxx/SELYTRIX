using System.Collections.Concurrent;
using Selytrix.Contracts.Events;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Models;
using Selytrix.Desktop.Services;

namespace Selytrix.Desktop.ChillMode;

/// <summary>One entry in the alarm display queue (PART 7.2: no uncontrolled flashing).</summary>
public record AlarmDisplay(EventDto Event, int Seconds);

/// <summary>
/// Chill-mode controller (spec PART 6): continuously produces the pill text from selected
/// statistics in single-value, rotation or multi-stat mode; alarms temporarily override it
/// via a priority queue. Lives on the UI thread only.
/// </summary>
public sealed class ChillModeRotator
{
    private readonly DesktopSettingsStore _settings;
    private readonly Dictionary<string, StatisticValue> _values = new();
    private readonly Dictionary<string, string> _displayNames = new();
    private readonly Dictionary<string, string?> _units = new();
    private readonly ConcurrentQueue<AlarmDisplay> _alarmQueue = new();
    private readonly List<AlarmDisplay> _activeAlarms = new();

    private int _rotationIndex;
    private System.Timers.Timer? _rotationTimer;

    public event Action<string, System.Drawing.Color>? TextChanged;

    public ChillModeRotator(DesktopSettingsStore settings) => _settings = settings;

    public void SetDisplayNames(IEnumerable<(string Id, string Name, string? Unit)> definitions)
    {
        foreach (var (id, name, unit) in definitions)
        {
            _displayNames[id] = name;
            _units[id] = unit;
        }
    }

    public void UpdateStatistics(IReadOnlyList<StatisticValue> values)
    {
        foreach (var v in values)
        {
            _values[v.Id] = v;
        }
        Render(false);
    }

    public void UpdateFromDto(IReadOnlyList<Contracts.Statistics.StatisticValueDto> dtos)
    {
        foreach (var dto in dtos)
        {
            _values[dto.Id] = new StatisticValue(
                dto.Id, dto.Value, dto.Unit, (DataFreshness)(int)dto.Freshness, dto.UpdatedAt, dto.HostResourceId, dto.HostName);
        }
        Render(false);
    }

    /// <summary>Queues an alarm; higher severity shows first and overrides the chill mode temporarily.</summary>
    public void EnqueueAlarm(EventDto evt)
    {
        var seconds = evt.Severity switch
        {
            Contracts.Events.SeverityDto.Critical => _settings.Current.AlarmSecondsCritical,
            Contracts.Events.SeverityDto.High => _settings.Current.AlarmSecondsHigh,
            Contracts.Events.SeverityDto.Warning => _settings.Current.AlarmSecondsWarning,
            _ => _settings.Current.AlarmSecondsInformation,
        };
        // Critical events can be pinned permanently (PART 7.2).
        if (evt.Severity == Contracts.Events.SeverityDto.Critical && _settings.Current.PinCriticalEvents)
        {
            seconds = int.MaxValue;
        }
        _alarmQueue.Enqueue(new AlarmDisplay(evt, seconds));
        Render(true);
    }

    public void AlarmResolved(Guid eventId)
    {
        _activeAlarms.RemoveAll(a => a.Event.Id == eventId);
        Render(true);
    }

    public void Start()
    {
        var interval = TimeSpan.FromSeconds(Math.Clamp(_settings.Current.RotationSeconds, 3, 30));
        _rotationTimer?.Dispose();
        _rotationTimer = new System.Timers.Timer(interval.TotalMilliseconds)
        {
            AutoReset = true,
        };
        _rotationTimer.Elapsed += (_, _) => Render(true);
        _rotationTimer.Start();
    }

    public void Stop()
    {
        _rotationTimer?.Dispose();
        _rotationTimer = null;
    }

    private void Render(bool advanceRotation)
    {
        ExpireAlarms();

        // Alarm overlay (PART 7.2): highest priority first, colors per severity.
        var alarm = _activeAlarms.Count > 0
            ? _activeAlarms.MaxBy(a => (int)MapSeverity(a.Event.Severity))
            : null;
        if (alarm is not null)
        {
            var label = Shorten(alarm.Event.Title, 28).ToUpperInvariant();
            TextChanged?.Invoke(label, StatisticFormatter.ColorFor(MapSeverity(alarm.Event.Severity)));
            return;
        }

        var s = _settings.Current;
        if (!s.ChillModeEnabled)
        {
            TextChanged?.Invoke("SELYTRIX", System.Drawing.Color.FromArgb(0x48, 0xC9, 0x95));
            return;
        }

        var selected = s.SelectedStatistics
            .Select(id => (Id: id, Value: _values.GetValueOrDefault(id)))
            .Where(t => t.Value is not null)
            .Select(t => StatisticFormatter.Format(t.Value!, s, _displayNames.GetValueOrDefault(t.Id), _units.GetValueOrDefault(t.Id)))
            .Where(f => f is not null)
            .Select(f => f!)
            .ToList();

        if (selected.Count == 0)
        {
            TextChanged?.Invoke("NO DATA", System.Drawing.Color.Gray);
            return;
        }

        switch (s.ChillModeDisplay)
        {
            case ChillModeDisplay.SingleValue:
                TextChanged?.Invoke(selected[0], ChillColor());
                break;

            case ChillModeDisplay.Rotation:
            {
                if (advanceRotation) _rotationIndex = (_rotationIndex + 1) % selected.Count;
                if (_rotationIndex >= selected.Count) _rotationIndex = 0;
                TextChanged?.Invoke(selected[_rotationIndex], ChillColor());
                break;
            }

            case ChillModeDisplay.MultiStat:
            {
                var max = Math.Max(20, s.MultiStatMaxCharacters);
                var parts = new List<string>();
                var length = 0;
                foreach (var part in selected)
                {
                    if (length + part.Length + 3 > max && parts.Count > 0) break;
                    parts.Add(part);
                    length += part.Length + 3;
                }
                TextChanged?.Invoke(string.Join(" · ", parts), ChillColor());
                break;
            }
        }
    }

    private void ExpireAlarms()
    {
        for (var i = _activeAlarms.Count - 1; i >= 0; i--)
        {
            var alarm = _activeAlarms[i];
            if (alarm.Seconds == int.MaxValue) continue;
            if (DateTimeOffset.UtcNow - (alarm.Event.LastSeenAt != default ? alarm.Event.LastSeenAt : DateTimeOffset.UtcNow) > TimeSpan.FromSeconds(alarm.Seconds))
            {
                _activeAlarms.RemoveAt(i);
            }
        }
        while (_alarmQueue.TryDequeue(out var queued))
        {
            _activeAlarms.Add(queued);
        }
    }

    private static Severity MapSeverity(Contracts.Events.SeverityDto dto) => (Severity)(int)dto;

    private static System.Drawing.Color ChillColor() => System.Drawing.Color.FromArgb(0x48, 0xC9, 0x95);

    private static string Shorten(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)] + "…";
}
