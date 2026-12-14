using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Selytrix.Contracts.Api;
using Selytrix.Contracts.Statistics;
using Selytrix.Desktop.Services;
using Windows.UI;
using Color = Windows.UI.Color;
using Thickness = Microsoft.UI.Xaml.Thickness;

namespace Selytrix.Desktop.Onboarding;

/// <summary>
/// Guided onboarding (spec PART 5): welcome → find Core → connect Node64 →
/// modules → chill mode → finish. Re-openable from settings without deleting data.
/// </summary>
public sealed class OnboardingWindow : Window
{
    private readonly DesktopSettingsStore _settings = App.Instance.Settings;

    private readonly Grid _root = new();
    private readonly Grid _stepWelcome = new();
    private readonly Grid _stepCore = new();
    private readonly Grid _stepNode64 = new();
    private readonly Grid _stepModules = new();
    private readonly Grid _stepChill = new();
    private readonly Grid _stepFinish = new();

    private readonly TextBox _coreUrlBox = new() { PlaceholderText = "http://nas.lan:8090", Text = "" };
    private readonly PasswordBox _coreTokenBox = new() { PlaceholderText = "Core access token (see NAS README)" };
    private readonly TextBox _node64UrlBox = new() { PlaceholderText = "http://node64.lan:8080" };
    private readonly PasswordBox _apiKeyBox = new() { PlaceholderText = "node64_…" };
    private readonly TextBlock _coreStatus = new();
    private readonly TextBlock _node64Status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly CheckBox _hcToggle = new() { Content = "Healthchecks", IsChecked = true };
    private readonly CheckBox _m64Toggle = new() { Content = "Monitor64", IsChecked = true };
    private readonly ComboBox _chillMode = new();
    private readonly TextBlock _httpWarning = new()
    {
        Foreground = new SolidColorBrush(Ui.Rgb(0xF3, 0xB8, 0x5B)),
        TextWrapping = TextWrapping.Wrap,
        Visibility = Visibility.Collapsed,
    };
    private readonly List<StatisticDefinitionDto> _catalog = [];

    public OnboardingWindow()
    {
        Title = "Welcome to SELYTRIX";
        SystemBackdrop = new MicaBackdrop();

        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var title = BuildTitle();
        _root.Children.Add(title);
        Grid.SetRow(title, 0);

        var host = new Grid();
        foreach (var step in new[] { _stepWelcome, _stepCore, _stepNode64, _stepModules, _stepChill, _stepFinish })
        {
            host.Children.Add(step);
            step.Visibility = step == _stepWelcome ? Visibility.Visible : Visibility.Collapsed;
        }
        _root.Children.Add(host);
        Grid.SetRow(host, 1);

        var nav = BuildNavButtons();
        _root.Children.Add(nav);
        Grid.SetRow(nav, 2);

        Content = _root;
        BuildSteps();
    }

    private FrameworkElement BuildTitle()
    {
        return new StackPanel
        {
            Margin = new Thickness(24, 20, 24, 8),
            Children =
            {
                new TextBlock
                {
                    Text = "Welcome to SELYTRIX",
                    FontSize = 24,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Ui.Rgb(0x56, 0xD6, 0xF5)),
                },
                new TextBlock
                {
                    Text = "Your infrastructure. In sight.",
                    FontSize = 14,
                    Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
                },
            },
        };
    }

    private FrameworkElement BuildNavButtons()
    {
        var nav = new Grid { Margin = new Thickness(24, 8, 24, 16) };
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        nav.Children.Add(new Button { Content = "Back", Margin = new Thickness(0, 0, 8, 0), IsEnabled = false });
        var next = new Button { Content = "Get Started", Style = Microsoft.UI.Xaml.Application.Current.Resources["AccentButtonStyle"] as Style };
        next.Click += (_, _) => NextStep();
        Grid.SetColumn(next, 1);
        nav.Children.Add(next);
        return nav;
    }

    private static TextBlock Heading(string text) => new()
    {
        Text = text,
        FontSize = 18,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Margin = new Thickness(0, 0, 0, 8),
    };

    private void BuildSteps()
    {
        _stepWelcome.Margin = new Thickness(24);
        _stepWelcome.Children.Add(new StackPanel
        {
            Children =
            {
                Heading("Welcome to SELYTRIX"),
                new TextBlock
                {
                    Text = "Connect your Node64 installation and bring your entire infrastructure into your Windows taskbar.",
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        });

        _stepCore.Margin = new Thickness(24);
        var corePanel = new StackPanel { Spacing = 10 };
        corePanel.Children.Add(Heading("Find SELYTRIX Core"));
        var discoverButton = new Button { Content = "Search network (mDNS)" };
        discoverButton.Click += async (_, _) =>
        {
            _coreStatus.Text = "Searching network…";
            var found = await MdnsDiscovery.DiscoverAsync(TimeSpan.FromSeconds(4));
            if (found.Count > 0)
            {
                _coreUrlBox.Text = $"http://{found[0].Host}:{found[0].Port}";
                _coreStatus.Text = $"Found: {_coreUrlBox.Text}";
            }
            else
            {
                _coreStatus.Text = "No Core found automatically. Enter the address manually (see NAS installation documentation).";
            }
        };
        corePanel.Children.Add(discoverButton);
        corePanel.Children.Add(new TextBlock { Text = "Core address (advanced)" });
        corePanel.Children.Add(_coreUrlBox);
        corePanel.Children.Add(new TextBlock { Text = "Core access token" });
        corePanel.Children.Add(_coreTokenBox);
        var testCore = new Button { Content = "Test connection" };
        testCore.Click += async (_, _) => await TestCoreAsync();
        corePanel.Children.Add(testCore);
        _coreStatus.TextWrapping = TextWrapping.Wrap;
        corePanel.Children.Add(_coreStatus);
        _stepCore.Children.Add(corePanel);

        _stepNode64.Margin = new Thickness(24);
        var node64Panel = new StackPanel { Spacing = 10 };
        node64Panel.Children.Add(Heading("Connect Node64"));
        node64Panel.Children.Add(new TextBlock { Text = "Node64 URL" });
        node64Panel.Children.Add(_node64UrlBox);
        node64Panel.Children.Add(new TextBlock { Text = "Node64 API-Key" });
        node64Panel.Children.Add(_apiKeyBox);
        var testNode64 = new Button { Content = "Test Connection" };
        testNode64.Click += async (_, _) => await TestNode64Async();
        node64Panel.Children.Add(testNode64);
        node64Panel.Children.Add(_httpWarning);
        _node64Status.TextWrapping = TextWrapping.Wrap;
        node64Panel.Children.Add(_node64Status);
        _stepNode64.Children.Add(node64Panel);

        _stepModules.Margin = new Thickness(24);
        var modulesPanel = new StackPanel { Spacing = 10 };
        modulesPanel.Children.Add(Heading("Modules"));
        modulesPanel.Children.Add(new TextBlock
        {
            Text = "Activate the recognized Node64 modules in SELYTRIX. Node64 itself will not be changed.",
            TextWrapping = TextWrapping.Wrap,
        });
        modulesPanel.Children.Add(_hcToggle);
        modulesPanel.Children.Add(_m64Toggle);
        _stepModules.Children.Add(modulesPanel);

        _stepChill.Margin = new Thickness(24);
        var chillPanel = new StackPanel { Spacing = 10 };
        chillPanel.Children.Add(Heading("Chill mode"));
        chillPanel.Children.Add(new TextBlock
        {
            Text = "Choose how SELYTRIX displays statistics in the taskbar.",
            TextWrapping = TextWrapping.Wrap,
        });
        _chillMode.Items.Add("Single value");
        _chillMode.Items.Add("Rotation");
        _chillMode.Items.Add("Multiple values");
        _chillMode.SelectedIndex = 1;
        chillPanel.Children.Add(_chillMode);
        chillPanel.Children.Add(new TextBlock
        {
            Text = "Preset: servers online, checks OK, active problems, CPU, RAM. Non-existent values are hidden automatically.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
        });
        _stepChill.Children.Add(chillPanel);

        _stepFinish.Margin = new Thickness(24);
        _stepFinish.Children.Add(new StackPanel
        {
            Children =
            {
                Heading("You're all set."),
                new TextBlock
                {
                    Text = "SELYTRIX is now watching over your infrastructure.",
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        });
    }

    private async System.Threading.Tasks.Task TestCoreAsync()
    {
        try
        {
            var bootstrap = await CoreClient.ProbeBootstrapAsync(_coreUrlBox.Text.Trim());
            _settings.Current.CoreUrl = _coreUrlBox.Text.Trim().TrimEnd('/');
            _settings.Current.CoreToken = _coreTokenBox.Password.Trim();
            _settings.Save();
            _coreStatus.Text = $"Connected: {bootstrap.Product} {bootstrap.Version} ({bootstrap.CoreName}).";
        }
        catch (CoreConnectionException ex)
        {
            _coreStatus.Text = ex.Message;
        }
    }

    private async System.Threading.Tasks.Task TestNode64Async()
    {
        var url = _node64UrlBox.Text.Trim();
        _httpWarning.Visibility = url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (_httpWarning.Visibility == Visibility.Visible)
        {
            _httpWarning.Text = "Warning: plain HTTP. The API key is transmitted unencrypted in your network. HTTPS is preferred.";
        }

        try
        {
            var result = await App.Instance.Core.TestNode64Async(url, _apiKeyBox.Password.Trim());
            if (result.Success)
            {
                var modules = string.Join(", ", result.DetectedModules);
                _node64Status.Text = $"Connected. Node64 {result.Node64Version}. Modules: {modules}.";
                foreach (var warning in result.Warnings)
                {
                    _node64Status.Text += $"\n{warning}";
                }
            }
            else
            {
                _node64Status.Text = $"Connection failed: {result.Error}";
            }
        }
        catch (CoreConnectionException ex)
        {
            _node64Status.Text = ex.Message;
        }
    }

    private void NextStep()
    {
        var order = new[] { _stepWelcome, _stepCore, _stepNode64, _stepModules, _stepChill, _stepFinish };
        var index = Array.IndexOf(order, order.First(s => s.Visibility == Visibility.Visible));
        if (index < order.Length - 1)
        {
            order[index].Visibility = Visibility.Collapsed;
            order[index + 1].Visibility = Visibility.Visible;
            if (index == 3) _ = LoadModuleStatusAsync();
            if (index + 1 == order.Length - 1)
            {
                SaveConfiguration();
            }
        }
        else
        {
            App.Instance.OnboardingCompleted();
        }
    }

    private async System.Threading.Tasks.Task LoadModuleStatusAsync()
    {
        try
        {
            var catalog = await App.Instance.Core.GetStatisticsCatalogAsync();
            _catalog.Clear();
            _catalog.AddRange(catalog);
        }
        catch (CoreConnectionException)
        {
        }
    }

    private void SaveConfiguration()
    {
        var s = _settings.Current;
        s.ChillModeDisplay = _chillMode.SelectedIndex switch
        {
            0 => ChillModeDisplay.SingleValue,
            2 => ChillModeDisplay.MultiStat,
            _ => ChillModeDisplay.Rotation,
        };
        s.HealthchecksModule = _hcToggle.IsChecked == true;
        s.Monitor64Module = _m64Toggle.IsChecked == true;
        _settings.Save();

        if (!string.IsNullOrWhiteSpace(_node64UrlBox.Text) && _apiKeyBox.Password.Length > 0)
        {
            _ = App.Instance.Core.SaveNode64Async(
                _node64UrlBox.Text.Trim().TrimEnd('/'),
                _apiKeyBox.Password.Trim(),
                _hcToggle.IsChecked == true,
                _m64Toggle.IsChecked == true);
        }
    }
}
