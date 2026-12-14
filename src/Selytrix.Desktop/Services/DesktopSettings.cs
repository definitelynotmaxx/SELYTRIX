using System.Text.Json;
using System.Text.Json.Serialization;

namespace Selytrix.Desktop.Services;

/// <summary>Chill-mode display mode (spec PART 6.1).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ChillModeDisplay
{
    SingleValue,
    Rotation,
    MultiStat,
}

/// <summary>Client-side settings. Persisted in %APPDATA%\Selytrix (spec PART 12: chill mode is per-client).</summary>
public sealed class DesktopSettings
{
    // --- Connection (PART 5) ---
    public string CoreUrl { get; set; } = string.Empty;
    public string CoreToken { get; set; } = string.Empty;
    public bool OnboardingCompleted { get; set; }

    // --- General (PART 11) ---
    public bool ShowTrayIcon { get; set; } = true;
    public bool ShowStatusPill { get; set; } = true;
    public bool StartWithWindows { get; set; } = true;
    public string Language { get; set; } = "en-US";
    public string Theme { get; set; } = "dark";

    // --- Data (PART 11) ---
    public bool HealthchecksModule { get; set; } = true;
    public bool Monitor64Module { get; set; } = true;

    // --- Chill mode (PART 6) ---
    public bool ChillModeEnabled { get; set; } = true;
    public ChillModeDisplay ChillModeDisplay { get; set; } = ChillModeDisplay.Rotation;
    public int RotationSeconds { get; set; } = 8;
    public int MultiStatMaxCharacters { get; set; } = 60;
    public List<string> SelectedStatistics { get; set; } = ["hosts.online", "healthchecks.online", "monitor64.problems", "monitor64.cpu.average", "monitor64.ram.average"];
    public int DecimalPlaces { get; set; } = 0;
    public bool ShowUnits { get; set; } = true;
    public Dictionary<string, string> CustomLabels { get; set; } = new();

    // --- Notifications (PART 7, 11) ---
    public bool NotifyCritical { get; set; } = true;
    public bool NotifyHigh { get; set; } = true;
    public bool NotifyWarning { get; set; } = false;
    public bool NotifyInformation { get; set; } = false;
    public bool NotifyResolved { get; set; } = true;
    public bool QuietTimesEnabled { get; set; } = false;
    public string QuietStart { get; set; } = "22:00";
    public string QuietEnd { get; set; } = "07:00";
    public List<string> QuietDays { get; set; } = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
    public bool CriticalBypassesQuietTimes { get; set; } = true;
    public int AlarmSecondsCritical { get; set; } = 15;
    public int AlarmSecondsHigh { get; set; } = 10;
    public int AlarmSecondsWarning { get; set; } = 8;
    public int AlarmSecondsInformation { get; set; } = 5;
    public bool PinCriticalEvents { get; set; } = false;
    public bool PlaySound { get; set; } = false;
}

/// <summary>Loads and persists desktop settings.</summary>
public sealed class DesktopSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;

    public DesktopSettingsStore()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Selytrix");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "settings.json");
        Current = Load();
    }

    public DesktopSettings Current { get; private set; }

    private DesktopSettings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                return JsonSerializer.Deserialize<DesktopSettings>(File.ReadAllText(_path), JsonOptions) ?? new DesktopSettings();
            }
        }
        catch (JsonException)
        {
        }
        return new DesktopSettings();
    }

    public void Save()
    {
        File.WriteAllText(_path, JsonSerializer.Serialize(Current, JsonOptions));
    }
}
