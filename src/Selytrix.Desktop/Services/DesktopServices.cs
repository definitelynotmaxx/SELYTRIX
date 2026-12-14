using Microsoft.Win32;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Models;

namespace Selytrix.Desktop.Services;

/// <summary>Manages the per-user autostart registry entry (PART 2.3: autostart on login, no admin rights).</summary>
public static class AutostartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SELYTRIX";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe))
            {
                key.SetValue(ValueName, $"\"{exe}\" --minimized");
            }
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}

/// <summary>
/// Formats statistics for the status pill (PART 6.2/6.3): decimals, units, custom labels,
/// and automatic hiding of unavailable values.
/// </summary>
public static class StatisticFormatter
{
    public static string? Format(StatisticValue value, DesktopSettings settings, string? displayName, string? unit)
    {
        if (value.Freshness == DataFreshness.Unavailable || value.Value is not { } raw)
        {
            return null; // Non-existent values are hidden automatically (PART 5.5).
        }

        var decimals = Math.Clamp(settings.DecimalPlaces, 0, 2);
        var text = Math.Round(raw, decimals).ToString("0." + new string('0', decimals), System.Globalization.CultureInfo.InvariantCulture);

        var label = settings.CustomLabels.TryGetValue(value.Id, out var custom) && custom.Length > 0
            ? custom
            : ShortLabel(value.Id, displayName);

        var unitSuffix = settings.ShowUnits && unit is { Length: > 0 } ? unit : string.Empty;
        return $"{label} {text}{unitSuffix}".Trim();
    }

    private static string ShortLabel(string id, string? displayName)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName.ToUpperInvariant();
        }
        var tail = id.Contains('.') ? id[(id.LastIndexOf('.') + 1)..] : id;
        return tail.ToUpperInvariant();
    }

    /// <summary>Severity color mapping used by tray icon, pill and popup (PART 7).</summary>
    public static System.Drawing.Color ColorFor(Severity severity) => severity switch
    {
        Severity.Critical => System.Drawing.Color.FromArgb(0xF1, 0x6C, 0x7A),
        Severity.High => System.Drawing.Color.FromArgb(0xF3, 0xB8, 0x5B),
        Severity.Warning => System.Drawing.Color.FromArgb(0xF3, 0xB8, 0x5B),
        Severity.Information => System.Drawing.Color.FromArgb(0x5C, 0x8D, 0xFF),
        Severity.Resolved => System.Drawing.Color.FromArgb(0x48, 0xC9, 0x95),
        _ => System.Drawing.Color.FromArgb(0x48, 0xC9, 0x95),
    };
}
