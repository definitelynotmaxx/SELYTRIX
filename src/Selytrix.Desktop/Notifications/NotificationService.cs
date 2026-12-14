using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Selytrix.Contracts.Events;
using Selytrix.Desktop.Services;

namespace Selytrix.Desktop.Notifications;

/// <summary>
/// Windows notifications via AppNotificationManager (PART 2.1/7). Respects the
/// notification priorities and quiet-time configuration (PART 7.3).
/// </summary>
public sealed class NotificationService
{
    private const string Aumid = "Selytrix";

    public NotificationService()
    {
        RegisterAumid();
    }

    /// <summary>
    /// Unpackaged apps need an AppUserModelId registered under HKCU so Windows
    /// shows notifications. No admin rights required.
    /// </summary>
    private static void RegisterAumid()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser
                .CreateSubKey(@"Software\Classes\AppUserModelId\" + Aumid);
            key.SetValue("DisplayName", "SELYTRIX");
        }
        catch (System.Security.SecurityException)
        {
            // Notifications unavailable in restricted environments; not fatal.
        }
    }

    private static bool InQuietTimes(DesktopSettings settings)
    {
        if (!settings.QuietTimesEnabled) return false;
        if (TimeSpan.TryParse(settings.QuietStart, out var start) && TimeSpan.TryParse(settings.QuietEnd, out var end))
        {
            var now = DateTime.Now.TimeOfDay;
            var inWindow = start <= end
                ? now >= start && now < end
                : now >= start || now < end;
            return inWindow;
        }
        return false;
    }

    public void ShowEvent(EventDto evt, DesktopSettings settings)
    {
        var allowed = evt.Severity switch
        {
            SeverityDto.Critical => settings.NotifyCritical,
            SeverityDto.High => settings.NotifyHigh,
            SeverityDto.Warning => settings.NotifyWarning,
            SeverityDto.Information => settings.NotifyInformation,
            _ => false,
        };
        if (!allowed) return;

        if (InQuietTimes(settings) &&
            !(evt.Severity == SeverityDto.Critical && settings.CriticalBypassesQuietTimes))
        {
            return;
        }

        var builder = new AppNotificationBuilder()
            .AddText(evt.Title)
            .AddText(evt.Description ?? evt.Category);
        AppNotificationManager.Default.Show(builder.BuildNotification());
    }

    public void ShowResolved(EventDto evt)
    {
        var builder = new AppNotificationBuilder()
            .AddText($"Resolved: {evt.Title}")
            .AddText("The problem has been resolved.");
        AppNotificationManager.Default.Show(builder.BuildNotification());
    }
}
