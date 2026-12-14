using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Runtime.InteropServices;
using Selytrix.Contracts.Api;
using Selytrix.Desktop.Services;
using Selytrix.Contracts.Events;
using Selytrix.Contracts.Statistics;
using Windows.System;
using Windows.UI;
using Color = Windows.UI.Color;
using HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment;
using Thickness = Microsoft.UI.Xaml.Thickness;

namespace Selytrix.Desktop.Popup;

/// <summary>
/// The Fluent popup (PART 10): header, three key figures, main problem, recent events, footer.
/// Acrylic material, compact 460×560, closes on Escape and on deactivation.
/// </summary>
public sealed class PopupWindow : Window
{
    private readonly TextBlock _statusBadge = new();
    private readonly TextBlock _tileHosts = new();
    private readonly TextBlock _tileWarnings = new();
    private readonly TextBlock _tileUpdates = new();
    private readonly StackPanel _problemPanel = new();
    private readonly StackPanel _eventsPanel = new();
    private readonly TextBlock _lastUpdate = new();
    private readonly TextBlock _emptyState = new();

    public PopupWindow()
    {
        Title = "SELYTRIX";
        SystemBackdrop = new DesktopAcrylicBackdrop();

        var root = new Grid { Background = new SolidColorBrush(Colors.Transparent) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = BuildHeader();
        root.Children.Add(header);
        Grid.SetRow(header, 0);

        var tiles = BuildTiles();
        root.Children.Add(tiles);
        Grid.SetRow(tiles, 1);

        root.Children.Add(_problemPanel);
        Grid.SetRow(_problemPanel, 2);

        var eventsSection = BuildEventsSection();
        root.Children.Add(eventsSection);
        Grid.SetRow(eventsSection, 3);

        var eventsScroll = new ScrollViewer
        {
            Content = _eventsPanel,
            Margin = new Thickness(16, 4, 16, 8),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        root.Children.Add(eventsScroll);
        Grid.SetRow(eventsScroll, 4);

        var footer = BuildFooter();
        root.Children.Add(footer);
        Grid.SetRow(footer, 5);

        Content = root;

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SetEscapeClose();
        SetEscapeClose();

        var presenter = (Microsoft.UI.Windowing.OverlappedPresenter)AppWindow.Presenter;
        presenter.IsResizable = true;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;

        _ = RefreshAsync();
    }

    private FrameworkElement BuildHeader()
    {
        var header = new Grid { Margin = new Thickness(16, 14, 16, 8) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel();
        left.Children.Add(new TextBlock
        {
            Text = "SELYTRIX",
            FontSize = 18,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Ui.Rgb(0x56, 0xD6, 0xF5)),
        });
        left.Children.Add(new TextBlock
        {
            Text = "Personal Infrastructure Assistant",
            FontSize = 12,
            Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
        });
        Grid.SetColumn(left, 0);

        _statusBadge.Text = "…";
        _statusBadge.FontSize = 12;
        Grid.SetColumn(_statusBadge, 1);
        header.Children.Add(left);
        header.Children.Add(_statusBadge);
        return header;
    }

    private FrameworkElement BuildTiles()
    {
        var grid = new Grid { Margin = new Thickness(16, 4, 16, 8) };
        for (var i = 0; i < 3; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        _tileHosts.FontSize = 25;
        _tileWarnings.FontSize = 25;
        _tileUpdates.FontSize = 25;
        grid.Children.Add(MakeTile(_tileHosts, "SERVER ONLINE", 0));
        grid.Children.Add(MakeTile(_tileWarnings, "WARNUNGEN", 1));
        grid.Children.Add(MakeTile(_tileUpdates, "UPDATES", 2));
        return grid;
    }

    private static StackPanel MakeTile(TextBlock value, string caption, int column)
    {
        var panel = new StackPanel
        {
            Background = new SolidColorBrush(Ui.Rgb(0x12, 0x1C, 0x28)),
            BorderBrush = new SolidColorBrush(Ui.Rgb(0x28, 0x38, 0x4A)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 8, 0),
        };
        value.Foreground = new SolidColorBrush(Colors.White);
        panel.Children.Add(value);
        panel.Children.Add(new TextBlock
        {
            Text = caption,
            FontSize = 12,
            Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
        });
        Grid.SetColumn(panel, column);
        return panel;
    }

    private FrameworkElement BuildEventsSection()
    {
        var panel = new StackPanel { Margin = new Thickness(16, 8, 16, 0) };
        panel.Children.Add(new TextBlock
        {
            Text = "AKTUELLE EREIGNISSE",
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
        });
        return panel;
    }

    private FrameworkElement BuildFooter()
    {
        var grid = new Grid { Margin = new Thickness(16, 4, 16, 12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _lastUpdate.Text = "Last update: –";
        _lastUpdate.FontSize = 12;
        _lastUpdate.Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD));
        Grid.SetColumn(_lastUpdate, 0);

        var settingsButton = new Button { Content = "Settings" };
        settingsButton.Click += (_, _) => { App.Instance.ShowSettings(); Close(); };
        Grid.SetColumn(settingsButton, 1);

        grid.Children.Add(_lastUpdate);
        grid.Children.Add(settingsButton);
        return grid;
    }

    public void PositionAboveTaskbar()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var (x, y) = TaskbarGeometry.PopupPosition(hwnd, 460, 560);
        AppWindow.Move(new Windows.Graphics.PointInt32(x, y));
        AppWindow.Resize(new Windows.Graphics.SizeInt32(460, 560));
    }

    private void SetEscapeClose()
    {
        // Escape closes the popup (PART 8.3): handled via AcceleratorKey in the root.
        var root = (Grid)Content;
        root.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Escape)
            {
                Close();
            }
        };
        root.Focus(FocusState.Programmatic);
    }

    public async System.Threading.Tasks.Task RefreshAsync()
    {
        try
        {
            var overview = await App.Instance.Core.GetOverviewAsync();
            Update(overview);
        }
        catch (CoreConnectionException ex)
        {
            _statusBadge.Text = "CORE OFFLINE";
            _statusBadge.Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD));
            _emptyState.Text = ex.Message;
            _emptyState.Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD));
            _eventsPanel.Children.Clear();
            _eventsPanel.Children.Add(_emptyState);
        }
    }

    public void Update(OverviewDto overview)
    {
        _tileHosts.Text = overview.HostsTotal > 0 ? $"{overview.HostsOnline}/{overview.HostsTotal}" : "–";
        _tileWarnings.Text = overview.Warnings.ToString();
        _tileUpdates.Text = overview.PendingUpdates.ToString();

        if (overview.PrimaryProblem is { } problem)
        {
            _problemPanel.Children.Clear();
            var severityColor = problem.Severity switch
            {
                SeverityDto.Critical => Ui.Rgb(0xF1, 0x6C, 0x7A),
                SeverityDto.High => Ui.Rgb(0xF3, 0xB8, 0x5B),
                SeverityDto.Warning => Ui.Rgb(0xF3, 0xB8, 0x5B),
                _ => Ui.Rgb(0x5C, 0x8D, 0xFF),
            };
            _problemPanel.Children.Add(new Border
            {
                Margin = new Thickness(16, 4, 16, 8),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Ui.Rgb(0x18, 0x25, 0x36)),
                BorderBrush = new SolidColorBrush(severityColor),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = problem.Title,
                            FontSize = 16,
                            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                            Foreground = new SolidColorBrush(severityColor),
                            TextWrapping = TextWrapping.Wrap,
                        },
                        new TextBlock
                        {
                            Text = problem.Description ?? problem.Category,
                            FontSize = 13,
                            Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
                            TextWrapping = TextWrapping.Wrap,
                        },
                    },
                },
            });
        }
        else
        {
            _problemPanel.Children.Clear();
        }

        var critical = overview.CriticalProblems;
        _statusBadge.Text = critical > 0 ? $"{critical} CRITICAL" : overview.OpenProblems > 0 ? $"{overview.OpenProblems} OPEN" : "ALL OK";
        _statusBadge.Foreground = critical > 0
            ? new SolidColorBrush(Ui.Rgb(0xF1, 0x6C, 0x7A))
            : new SolidColorBrush(Ui.Rgb(0x48, 0xC9, 0x95));

        _lastUpdate.Text = $"Last update: {overview.GeneratedAt.LocalDateTime:HH:mm:ss}";

        // Events are fetched from the Core; only real Node64 data is shown (PART 10.4).
        _ = LoadEventsAsync();
    }

    private async System.Threading.Tasks.Task LoadEventsAsync()
    {
        try
        {
            var events = await App.Instance.Core.GetEventsAsync(take: 20);
            _eventsPanel.Children.Clear();
            if (events.Count == 0)
            {
                _eventsPanel.Children.Add(new TextBlock
                {
                    Text = "No current events.",
                    FontSize = 13,
                    Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
                });
                return;
            }
            foreach (var evt in events)
            {
                _eventsPanel.Children.Add(MakeEventRow(evt));
            }
        }
        catch (CoreConnectionException)
        {
        }
    }

    private static FrameworkElement MakeEventRow(EventDto evt)
    {
        var color = evt.Severity switch
        {
            SeverityDto.Critical => Ui.Rgb(0xF1, 0x6C, 0x7A),
            SeverityDto.High => Ui.Rgb(0xF3, 0xB8, 0x5B),
            SeverityDto.Warning => Ui.Rgb(0xF3, 0xB8, 0x5B),
            SeverityDto.Resolved => Ui.Rgb(0x48, 0xC9, 0x95),
            _ => Ui.Rgb(0x5C, 0x8D, 0xFF),
        };
        var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var dot = new Grid
        {
            Width = 10, Height = 10,
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(color),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
        };
        Grid.SetColumn(dot, 0);

        var center = new StackPanel();
        center.Children.Add(new TextBlock
        {
            Text = evt.Title,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            TextWrapping = TextWrapping.Wrap,
        });
        center.Children.Add(new TextBlock
        {
            Text = evt.Description ?? evt.Category,
            FontSize = 12,
            Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
            TextWrapping = TextWrapping.Wrap,
        });
        Grid.SetColumn(center, 1);

        var time = new TextBlock
        {
            Text = evt.LastSeenAt.LocalDateTime.ToString("HH:mm"),
            FontSize = 12,
            Foreground = new SolidColorBrush(Ui.Rgb(0x9A, 0xAA, 0xBD)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(time, 2);

        row.Children.Add(dot);
        row.Children.Add(center);
        row.Children.Add(time);
        return row;
    }
}

/// <summary>Shared Win32 taskbar geometry for pill and popup positioning.</summary>
internal static class TaskbarGeometry
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr FindWindow(string className, string? windowName);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    /// <summary>Computes a popup position directly above the taskbar of the tray's monitor.</summary>
    public static (int X, int Y) PopupPosition(IntPtr referenceWindow, int width, int height)
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !GetWindowRect(taskbar, out var rect))
        {
            return (0, 0);
        }
        var x = rect.Right - width - 16;
        var y = rect.Top - height - 8;
        if (x < rect.Left) x = rect.Left;
        if (y < 0) y = 0;
        return (x, y);
    }
}
