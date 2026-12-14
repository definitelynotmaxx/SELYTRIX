using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Selytrix.Desktop.Tray;

/// <summary>
/// Native tray integration via Shell_NotifyIcon (PART 8.1). Owns a message-only window
/// that receives the tray callbacks and shows the native context menu.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private const int WmUser = 0x0400;
    private const int WmTrayCallback = WmUser + 1;
    private const int WmTaskbarCreated = 0x001E; // Explorer restart: re-register the icon.

    private const int NimAdd = 0x0;
    private const int NimModify = 0x1;
    private const int NimDelete = 0x2;
    private const int NifMessage = 0x1;
    private const int NifIcon = 0x2;
    private const int NifTip = 0x4;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Shell_NotifyIcon(int message, ref NOTIFYICONDATA data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(
        uint style, string className, string windowName, uint styleEx,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX wndClass);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetMessage(out MSG msg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG msg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG msg);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hWnd, IntPtr unused);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, IntPtr id, string text);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hWnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    private static WNDCLASSEX RegisterWindowClass(string name, IntPtr proc)
    {
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = proc,
            lpszClassName = name,
        };
        _ = RegisterClassEx(ref wc);
        return wc;
    }

    private readonly string _className = "SelytrixTrayWindow_" + Guid.NewGuid().ToString("N");
    private IntPtr _window;
    private IntPtr _messageWindowProc;
    private bool _added;
    private Icon? _currentIcon;

    // GC anchor: native code keeps calling this delegate for the lifetime of the process.
    // Without a managed reference the GC collects it and the next message crashes (FailFast).
    private readonly WndProcDelegate _wndProcDelegate;

    /// <summary>Raised when the user selects a context-menu entry (index shown in <see cref="MenuItems"/>).</summary>
    public event Action<int>? MenuSelected;
    /// <summary>Raised on left click: open the popup (PART 8.3).</summary>
    public event Action? OpenRequested;

    public IReadOnlyList<string> MenuItems { get; private set; } =
    [
        "Open SELYTRIX",
        "Dashboard",
        "Events",
        "Settings",
        "Check connection",
        "Exit",
    ];

    public TrayIconService()
    {
        _wndProcDelegate = OnWndProc;
        _messageWindowProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate);
        RegisterWindowClass(_className, _messageWindowProc);
        _window = CreateWindowEx(0x08000000 /*WS_EX_NOACTIVATE*/, _className, "SELYTRIX", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

        var thread = new Thread(MessagePump) { IsBackground = true, Name = "SelytrixTray" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private IntPtr OnWndProc(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmTrayCallback)
        {
            var mouseEvent = (int)(long)lParam & 0xFFFF;
            switch (mouseEvent)
            {
                case 0x0202: // WM_LBUTTONUP
                    OpenRequested?.Invoke();
                    break;
                case 0x0205: // WM_RBUTTONUP
                    ShowContextMenu();
                    break;
            }
            return IntPtr.Zero;
        }
        if (msg == WmTaskbarCreated)
        {
            _added = false; // Explorer restarted; re-add on next Show.
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void MessagePump()
    {
        while (GetMessage(out var msg, IntPtr.Zero, 0, 0))
        {
            _ = TranslateMessage(ref msg);
            _ = DispatchMessage(ref msg);
        }
    }

    /// <summary>Adds or updates the tray icon with the state color (green/yellow/red/gray, PART 8.1).</summary>
    public void Show(Color color, string tooltip)
    {
        var icon = CreateCircleIcon(color);
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _window,
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = WmTrayCallback,
            hIcon = icon.Handle,
            szTip = tooltip,
        };
        Shell_NotifyIcon(_added ? NimModify : NimAdd, ref data);
        _added = true;
        var old = _currentIcon;
        _currentIcon = icon;
        old?.Dispose();
    }

    public void Hide()
    {
        if (!_added) return;
        var data = new NOTIFYICONDATA { cbSize = Marshal.SizeOf<NOTIFYICONDATA>(), hWnd = _window, uID = 1 };
        Shell_NotifyIcon(NimDelete, ref data);
        _added = false;
    }

    private void ShowContextMenu()
    {
        var menu = CreatePopupMenu();
        for (var i = 0; i < MenuItems.Count; i++)
        {
            AppendMenu(menu, 0, new IntPtr(i + 1), MenuItems[i]);
        }
        GetCursorPos(out var point);
        _ = SetForegroundWindow(_window);
        var selection = TrackPopupMenuEx(menu, 0x0180 /*TPM_RETURNCMD | TPM_RIGHTBUTTON*/, point.X, point.Y, _window, IntPtr.Zero);
        _ = DestroyMenu(menu);
        if (selection > 0)
        {
            MenuSelected?.Invoke((int)selection - 1);
        }
    }

    /// <summary>Draws a simple, replaceable placeholder icon (PART 9.4: swap without UI changes).</summary>
    private static Icon CreateCircleIcon(Color color)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, 6, 6, 20, 20);
            using var pen = new Pen(Color.FromArgb(0x28, 0x38, 0x4A), 2);
            g.DrawEllipse(pen, 5, 5, 22, 22);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    public void Dispose()
    {
        Hide();
        _currentIcon?.Dispose();
        if (_window != IntPtr.Zero)
        {
            _ = DestroyWindow(_window);
        }
    }
}
