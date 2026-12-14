using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Selytrix.Desktop.StatusPill;

/// <summary>
/// The taskbar status pill (PART 8.2): a frameless, non-activating overlay window
/// positioned next to the system tray. Not part of the tray API, no Explorer hacks.
/// </summary>
public sealed class StatusPillWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExTopmost = 0x00000008;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr FindWindow(string className, string? windowName);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    private readonly TextBlock _text;
    private readonly Grid _root;
    private readonly Grid _statusDot;
    private readonly Border _pillBorder;

    public StatusPillWindow()
    {
        Title = "SELYTRIX Status Pill";
        SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();

        _root = new Grid
        {
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            CornerRadius = new CornerRadius(12),
        };
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _statusDot = new Grid
        {
            Width = 10,
            Height = 10,
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(Colors.Gray),
            Margin = new Thickness(12, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(_statusDot, 0);

        _text = new TextBlock
        {
            Text = "SELYTRIX",
            FontFamily = new FontFamily("Segoe UI Variable Display"),
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Ui.Rgb(0xF3, 0xF7, 0xFC)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
        };
        Grid.SetColumn(_text, 1);

        _pillBorder = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderBrush = new SolidColorBrush(Ui.Rgb(0x28, 0x38, 0x4A)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x12, 0x1C, 0x28)),
            Padding = new Thickness(0),
            Child = _root,
        };
        Content = _pillBorder;

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var exStyle = GetWindowLong(hwnd, GwlExStyle);
        SetWindowLong(hwnd, GwlExStyle, exStyle | WsExNoActivate | WsExToolWindow | WsExTopmost);

        // Frameless via presenter.
        var presenter = (Microsoft.UI.Windowing.OverlappedPresenter)AppWindow.Presenter;
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.IsShownInSwitchers = false;
    }

    /// <summary>Positions the pill in the taskbar, left of the system tray, on the right monitor (PART 8.2).</summary>
    public void Reposition()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero)
        {
            Hide();
            return;
        }
        if (!GetWindowRect(taskbar, out var rect))
        {
            return;
        }
        var isVertical = rect.Bottom - rect.Top > rect.Right - rect.Left;
        var scale = this.GetScaleFactor();

        var pillWidth = (int)(180 * scale);
        var pillHeight = (int)(32 * scale);
        int x, y;
        if (isVertical)
        {
            x = rect.Right - pillWidth - 8;
            y = rect.Top + 8;
        }
        else
        {
            // Left of the notification area: never cover clock or tray icons (PART 8.2).
            x = rect.Right - pillWidth - (int)(200 * scale);
            y = rect.Bottom - (int)((rect.Bottom - rect.Top) / 2.0 * 1) - pillHeight / 2 - 1;
            y = rect.Top + ((rect.Bottom - rect.Top) - pillHeight) / 2;
        }
        SetWindowPos(hwnd, new IntPtr(-1), x, y, pillWidth, pillHeight, 0x0040 /*SWP_SHOWWINDOW*/);
    }

    /// <summary>Updates the pill content (statistics, alarms, staleness).</summary>
    public void Update(string text, System.Drawing.Color statusColor)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _text.Text = text;
            _statusDot.Background = new SolidColorBrush(
                Color.FromArgb(255, statusColor.R, statusColor.G, statusColor.B));
        });
    }

    public new void Hide() => AppWindow.Hide();

    public new void Show()
    {
        Reposition();
        AppWindow.Show(false);
    }
}

internal static class ScaleHelper
{
    public static double GetScaleFactor(this Window window)
    {
        // The XAML root scale accounts for per-monitor DPI (PART 8.2: DPI scaling).
        var scale = window.Content is null ? 1.0 : window.Content.XamlRoot is { } root ? root.RasterizationScale : 1.0;
        return scale <= 0 ? 1.0 : scale;
    }
}
