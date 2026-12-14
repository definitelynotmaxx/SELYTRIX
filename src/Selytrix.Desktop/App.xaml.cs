using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppNotifications;
using Selytrix.Contracts.Api;
using Selytrix.Contracts.Events;
using Selytrix.Desktop.ChillMode;
using Selytrix.Desktop.Notifications;
using Selytrix.Desktop.Services;
using Selytrix.Desktop.StatusPill;
using Selytrix.Desktop.Tray;
using Windows.System;
using DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue;

namespace Selytrix.Desktop;

/// <summary>
/// Application entry: wires DI-ish singletons, tray, status pill, chill mode, notifications
/// and decides between onboarding and normal startup (PART 5.6).
/// </summary>
public partial class App : Application
{
    public static App Instance { get; private set; } = null!;

    private readonly DispatcherQueue _dispatcher;
    private DesktopSettingsStore _settings = null!;
    private CoreClient _core = null!;
    private TrayIconService? _tray;
    private StatusPillWindow? _pill;
    private ChillModeRotator _chill = null!;
    private NotificationService _notifications = null!;
    private Popup.PopupWindow? _popup;
    private Onboarding.OnboardingWindow? _onboarding;
    private Settings.SettingsWindow? _settingsWindow;

    public App()
    {
        Instance = this;
        _dispatcher = DispatcherQueue.GetForCurrentThread();
    }

    public DesktopSettingsStore Settings => _settings;
    public CoreClient Core => _core;
    public ChillModeRotator Chill => _chill;
    public DispatcherQueue UiDispatcher => _dispatcher;

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        InstallCrashLogging();
        _settings = new DesktopSettingsStore();
        _core = new CoreClient(_settings);
        _chill = new ChillModeRotator(_settings);
        _notifications = new NotificationService();

        AppNotificationManager.Default.NotificationInvoked += (_, _) => ShowPopup();
        AppNotificationManager.Default.Register();

        _tray = new TrayIconService();
        _tray.OpenRequested += ShowPopup;
        _tray.MenuSelected += OnMenuSelected;

        _core.StatisticsUpdated += dtos => _dispatcher.TryEnqueue(() => _chill.UpdateFromDto(dtos));
        _core.EventCreated += evt => _dispatcher.TryEnqueue(() =>
        {
            _chill.EnqueueAlarm(evt);
            _notifications.ShowEvent(evt, _settings.Current);
        });
        _core.EventResolved += evt => _dispatcher.TryEnqueue(() =>
        {
            _chill.AlarmResolved(evt.Id);
            if (_settings.Current.NotifyResolved)
            {
                _notifications.ShowResolved(evt);
            }
        });
        _core.ConnectionStateChanged += state => _dispatcher.TryEnqueue(() =>
        {
            var color = state == "online"
                ? System.Drawing.Color.FromArgb(0x48, 0xC9, 0x95)
                : System.Drawing.Color.Gray;
            _tray?.Show(color, state == "online" ? "SELYTRIX – connected" : "SELYTRIX – Core offline");
        });

        if (_settings.Current.OnboardingCompleted)
        {
            StartNormalAsync();
        }
        else
        {
            _onboarding = new Onboarding.OnboardingWindow();
            _onboarding.Activate();
        }
    }

    private async void StartNormalAsync()
    {
        if (_settings.Current.StartWithWindows)
        {
            AutostartService.SetEnabled(true);
        }
        await _core.StartLiveUpdatesAsync();
        await RefreshOnceAsync();
        StartTrayAndPill();
    }

    private async System.Threading.Tasks.Task RefreshOnceAsync()
    {
        try
        {
            var statistics = await _core.GetStatisticsAsync();
            _chill.UpdateFromDto(statistics);
        }
        catch (CoreConnectionException)
        {
            // Core offline: the pill shows NO DATA and the tray icon goes gray (PART 6.5).
            _chill.UpdateFromDto([]);
        }
    }

    public void StartTrayAndPill()
    {
        _tray?.Show(System.Drawing.Color.FromArgb(0x48, 0xC9, 0x95), "SELYTRIX – Your infrastructure. In sight.");
        if (_settings.Current.ShowStatusPill && _pill is null)
        {
            _pill = new StatusPillWindow();
            _chill.TextChanged += (text, color) => _pill?.Update(text, color);
            _pill.Activate();
            _pill.Show();
        }
    }

    private void OnMenuSelected(int index)
    {
        switch (index)
        {
            case 0: ShowPopup(); break;
            case 3: ShowSettings(); break;
            case 4: _ = RefreshOnceAsync(); break;
            case 5: ExitApp(); break;
        }
    }

    public void ShowPopup()
    {
        if (_popup is null)
        {
            _popup = new Popup.PopupWindow();
            _popup.Closed += (_, _) => _popup = null;
        }
        _popup.Activate();
        _popup.PositionAboveTaskbar();
    }

    public void ShowSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new Settings.SettingsWindow();
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }
        _settingsWindow.Activate();
    }

    public void OnboardingCompleted()
    {
        _settings.Current.OnboardingCompleted = true;
        _settings.Save();
        _onboarding?.Close();
        _onboarding = null;
        StartNormalAsync();
    }

    private void ExitApp()
    {
        _tray?.Dispose();
        Environment.Exit(0);
    }

    /// <summary>Writes unhandled exceptions to %APPDATA%\Selytrix\crash.log (PART 11: Protokollierung).</summary>
    private void InstallCrashLogging()
    {
        void Log(string source, Exception? ex)
        {
            try
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Selytrix");
                Directory.CreateDirectory(dir);
                File.AppendAllText(
                    Path.Combine(dir, "crash.log"),
                    $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {source}: {ex}{Environment.NewLine}{Environment.NewLine}");
            }
            catch (IOException)
            {
            }
        }

        this.UnhandledException += (_, e) => Log("XAML", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log("AppDomain", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => Log("Task", e.Exception);
    }
}
