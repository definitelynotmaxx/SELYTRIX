using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Selytrix.Desktop.Services;
using Windows.UI;
using Color = Windows.UI.Color;
using Thickness = Microsoft.UI.Xaml.Thickness;

namespace Selytrix.Desktop.Settings;

/// <summary>
/// The settings area (spec PART 11): general, chill mode, data, notifications,
/// connections and advanced settings. Changes take effect immediately and are persistent.
/// </summary>
public sealed class SettingsWindow : Window
{
    private readonly DesktopSettingsStore _store = App.Instance.Settings;

    private readonly CheckBox _autostart = new() { Content = "Start with Windows" };
    private readonly CheckBox _pillToggle = new() { Content = "Show status pill" };
    private readonly CheckBox _trayToggle = new() { Content = "Show tray icon" };
    private readonly CheckBox _chillToggle = new() { Content = "Chill mode active" };
    private readonly ComboBox _chillMode = new();
    private readonly NumberBox _rotationSeconds = new() { Minimum = 3, Maximum = 30, Value = 8 };
    private readonly NumberBox _decimals = new() { Minimum = 0, Maximum = 2, Value = 0 };
    private readonly CheckBox _showUnits = new() { Content = "Show units" };
    private readonly CheckBox _notifyCritical = new() { Content = "Critical" };
    private readonly CheckBox _notifyHigh = new() { Content = "High" };
    private readonly CheckBox _notifyWarning = new() { Content = "Warning" };
    private readonly CheckBox _notifyInfo = new() { Content = "Information" };
    private readonly CheckBox _notifyResolved = new() { Content = "All-clears (Resolved)" };
    private readonly CheckBox _quietTimes = new() { Content = "Quiet times active" };
    private readonly TextBox _quietStart = new();
    private readonly TextBox _quietEnd = new();
    private readonly TextBlock _connectionStatus = new() { TextWrapping = TextWrapping.Wrap };

    public SettingsWindow()
    {
        Title = "SELYTRIX Settings";
        SystemBackdrop = new MicaBackdrop();

        var scroll = new ScrollViewer { Padding = new Thickness(24, 20, 24, 24) };
        var panel = new StackPanel { Spacing = 16 };

        panel.Children.Add(new TextBlock
        {
            Text = "SELYTRIX Settings",
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });

        panel.Children.Add(MakeSection("General", _autostart, _trayToggle, _pillToggle));

        panel.Children.Add(MakeSection("Chill mode", _chillToggle,
            new TextBlock { Text = "Display mode" }, _chillMode,
            new TextBlock { Text = "Rotation interval (seconds)" }, _rotationSeconds,
            new TextBlock { Text = "Decimal places" }, _decimals,
            _showUnits));

        panel.Children.Add(MakeSection("Notifications", _notifyCritical, _notifyHigh, _notifyWarning, _notifyInfo, _notifyResolved,
            _quietTimes,
            new TextBlock { Text = "Quiet times start (HH:mm)" }, _quietStart,
            new TextBlock { Text = "Quiet times end (HH:mm)" }, _quietEnd));

        var reconnectButton = new Button { Content = "Test connection" };
        reconnectButton.Click += async (_, _) => await TestConnectionAsync();
        var onboardingButton = new Button { Content = "Restart onboarding" };
        onboardingButton.Click += (_, _) =>
        {
            Close();
            new Onboarding.OnboardingWindow().Activate();
        };
        panel.Children.Add(MakeSection("Connections", _connectionStatus, reconnectButton, onboardingButton));

        scroll.Content = panel;
        Content = scroll;

        LoadFromSettings();
        HookEvents();
    }

    private static Border MakeSection(string title, params object[] children)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        foreach (var child in children)
        {
            if (child is TextBlock t && t.Text == title) continue;
            panel.Children.Add((FrameworkElement)child);
        }
        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(0x40, 0x12, 0x1C, 0x28)),
            BorderBrush = new SolidColorBrush(Ui.Rgb(0x28, 0x38, 0x4A)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            Child = panel,
        };
    }

    private void LoadFromSettings()
    {
        var s = _store.Current;
        _autostart.IsChecked = s.StartWithWindows;
        _pillToggle.IsChecked = s.ShowStatusPill;
        _trayToggle.IsChecked = s.ShowTrayIcon;
        _chillToggle.IsChecked = s.ChillModeEnabled;
        _chillMode.Items.Add("Single value");
        _chillMode.Items.Add("Rotation");
        _chillMode.Items.Add("Multiple values");
        _chillMode.SelectedIndex = (int)s.ChillModeDisplay;
        _rotationSeconds.Value = s.RotationSeconds;
        _decimals.Value = s.DecimalPlaces;
        _showUnits.IsChecked = s.ShowUnits;
        _notifyCritical.IsChecked = s.NotifyCritical;
        _notifyHigh.IsChecked = s.NotifyHigh;
        _notifyWarning.IsChecked = s.NotifyWarning;
        _notifyInfo.IsChecked = s.NotifyInformation;
        _notifyResolved.IsChecked = s.NotifyResolved;
        _quietTimes.IsChecked = s.QuietTimesEnabled;
        _quietStart.Text = s.QuietStart;
        _quietEnd.Text = s.QuietEnd;
    }

    private void HookEvents()
    {
        _autostart.Click += (_, _) =>
        {
            _store.Current.StartWithWindows = _autostart.IsChecked == true;
            AutostartService.SetEnabled(_store.Current.StartWithWindows);
            _store.Save();
        };
        _chillToggle.Click += (_, _) => { _store.Current.ChillModeEnabled = _chillToggle.IsChecked == true; _store.Save(); };
        _chillMode.SelectionChanged += (_, _) =>
        {
            if (_chillMode.SelectedIndex >= 0)
            {
                _store.Current.ChillModeDisplay = (ChillModeDisplay)_chillMode.SelectedIndex;
                _store.Save();
                App.Instance.Chill.Start();
            }
        };
        _rotationSeconds.ValueChanged += (_, _) =>
        {
            _store.Current.RotationSeconds = (int)_rotationSeconds.Value;
            _store.Save();
            App.Instance.Chill.Start();
        };
        _decimals.ValueChanged += (_, _) => { _store.Current.DecimalPlaces = (int)_decimals.Value; _store.Save(); };
        _showUnits.Click += (_, _) => { _store.Current.ShowUnits = _showUnits.IsChecked == true; _store.Save(); };
        foreach (var box in new[] { _notifyCritical, _notifyHigh, _notifyWarning, _notifyInfo, _notifyResolved, _quietTimes })
        {
            box.Click += (_, _) => PersistNotifications();
        }
        _quietStart.LostFocus += (_, _) => PersistNotifications();
        _quietEnd.LostFocus += (_, _) => PersistNotifications();
        _pillToggle.Click += (_, _) => { _store.Current.ShowStatusPill = _pillToggle.IsChecked == true; _store.Save(); };
        _trayToggle.Click += (_, _) => { _store.Current.ShowTrayIcon = _trayToggle.IsChecked == true; _store.Save(); };
    }

    private void PersistNotifications()
    {
        var s = _store.Current;
        s.NotifyCritical = _notifyCritical.IsChecked == true;
        s.NotifyHigh = _notifyHigh.IsChecked == true;
        s.NotifyWarning = _notifyWarning.IsChecked == true;
        s.NotifyInformation = _notifyInfo.IsChecked == true;
        s.NotifyResolved = _notifyResolved.IsChecked == true;
        s.QuietTimesEnabled = _quietTimes.IsChecked == true;
        s.QuietStart = _quietStart.Text.Length > 0 ? _quietStart.Text : s.QuietStart;
        s.QuietEnd = _quietEnd.Text.Length > 0 ? _quietEnd.Text : s.QuietEnd;
        _store.Save();
    }

    private async System.Threading.Tasks.Task TestConnectionAsync()
    {
        try
        {
            var bootstrap = await CoreClient.ProbeBootstrapAsync(_store.Current.CoreUrl);
            _connectionStatus.Text = $"Connected: {bootstrap.Product} {bootstrap.Version}.";
        }
        catch (CoreConnectionException ex)
        {
            _connectionStatus.Text = ex.Message;
        }
    }
}
