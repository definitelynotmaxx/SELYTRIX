using System.Text.Json;
using System.Text.Json.Serialization;

namespace Selytrix.Core.Configuration;

/// <summary>Persisted Core settings. Stored as JSON next to the database (spec PART 11, PART 6.4).</summary>
public sealed class CoreSettings
{
    public string CoreName { get; set; } = "SELYTRIX Core";
    public int HealthchecksIntervalSeconds { get; set; } = 30;
    public int Monitor64IntervalSeconds { get; set; } = 60;
    public int EventsIntervalSeconds { get; set; } = 30;
    public int DataRetentionDays { get; set; } = 30;
    public bool MdnsDiscoveryEnabled { get; set; } = true;
    public string? Node64BaseUrl { get; set; }
    public bool HealthchecksEnabled { get; set; } = true;
    public bool Monitor64Enabled { get; set; } = true;
    /// <summary>Node64 API key reference is stored in the database (encrypted); never here.</summary>
    [JsonIgnore]
    public string? ApiKey => null;
}

/// <summary>Loads and persists <see cref="CoreSettings"/> as JSON.</summary>
public sealed class CoreSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;
    private readonly object _lock = new();

    public CoreSettingsStore(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _path = Path.Combine(dataDirectory, "settings.json");
        Current = Load();
    }

    public CoreSettings Current { get; private set; }

    private CoreSettings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                return JsonSerializer.Deserialize<CoreSettings>(File.ReadAllText(_path), JsonOptions) ?? new CoreSettings();
            }
        }
        catch (JsonException)
        {
            // Corrupt settings: fall back to defaults rather than crash.
        }
        return new CoreSettings();
    }

    public void Save()
    {
        lock (_lock)
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(Current, JsonOptions));
        }
    }
}
