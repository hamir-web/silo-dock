using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Forms = System.Windows.Forms;

namespace HamirDock;

/// <summary>
/// Real Win32 non-layered acrylic HWND kept immediately behind a pixel-alpha WPF HWND.
/// The foreground WPF window contains ONLY UI pixels; it never becomes the DWM glass surface.
/// Native DWM backdrop and WPF per-pixel transparency must not share an HWND.
/// </summary>
internal sealed class NativeBackdropHost : IDisposable
{
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMSBT_TRANSIENTWINDOW = 3;
    private const int DWMWCP_ROUND = 2;
    private const int WCA_ACCENT_POLICY = 19;
    private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
    private const uint WS_POPUP = 0x80000000;
    private const uint WS_EX_TOOLWINDOW = 0x00000080;
    private const uint WS_EX_NOACTIVATE = 0x08000000;
    private const uint WS_EX_TRANSPARENT = 0x00000020;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int SW_HIDE = 0;
    private const int HTTRANSPARENT = -1;
    private const int MA_NOACTIVATE = 3;
    private const int WM_NCHITTEST = 0x0084;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int WM_ERASEBKGND = 0x0014;

    private static readonly WindowProc Callback = Dispatch;
    private static readonly string ClassName = "HamirDock.NonLayeredAcrylicHost.v040";
    private static readonly object ClassSync = new();
    private static bool _classRegistered;

    private readonly Window _foreground;
    private readonly IntPtr _foregroundHwnd;
    private readonly DockConfig _config;
    private IntPtr _hwnd;
    private bool _visible;
    private bool _disposed;
    private string _renderer = "none";
    private uint _lastWindowWidth, _lastWindowHeight;
    private int _lastTintAlpha = -1;

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins { public int Left, Right, Top, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy { public int AccentState, AccentFlags, GradientColor, AnimationId; }
    [StructLayout(LayoutKind.Sequential)]
    private struct CompositionAttributeData { public int Attribute; public IntPtr Data; public int SizeOfData; }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr WindowProc(IntPtr hwnd, uint message, IntPtr wparam, IntPtr lparam);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClassEx
    {
        public uint Size;
        public uint Style;
        public WindowProc Proc;
        public int ClassExtra;
        public int WindowExtra;
        public IntPtr Instance;
        public IntPtr Icon;
        public IntPtr Cursor;
        public IntPtr BackgroundBrush;
        [MarshalAs(UnmanagedType.LPWStr)] public string? MenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string ClassName;
        public IntPtr SmallIcon;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassEx(ref WindowClassEx info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint exStyle, string className, string title, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DefWindowProc(IntPtr h, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ShowWindow(IntPtr hwnd, int show);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowCompositionAttribute(IntPtr hwnd, ref CompositionAttributeData data);

    internal NativeBackdropHost(Window foreground, IntPtr foregroundHwnd, DockConfig config)
    {
        _foreground = foreground;
        _foregroundHwnd = foregroundHwnd;
        _config = config;
        RegisterClass();
        _hwnd = CreateWindowEx(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT,
            ClassName, "HamirDock Acrylic backdrop", WS_POPUP,
            0, 0, 32, 32, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
        if (_hwnd == IntPtr.Zero)
        {
            Trace("host-create FAILED win32=" + Marshal.GetLastWin32Error());
            return;
        }
        ApplyBackdrop();
    }

    private static void RegisterClass()
    {
        lock (ClassSync)
        {
            if (_classRegistered) return;
            var info = new WindowClassEx
            {
                Size = (uint)Marshal.SizeOf<WindowClassEx>(),
                Proc = Callback,
                Instance = GetModuleHandle(null),
                ClassName = ClassName,
                // No GDI background brush: do NOT paint a solid color on the acrylic host.
                BackgroundBrush = IntPtr.Zero
            };
            var result = RegisterClassEx(ref info);
            if (result == 0 && Marshal.GetLastWin32Error() != 1410)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "Acrylic window class registration failed");
            _classRegistered = true;
        }
    }

    private static IntPtr Dispatch(IntPtr hwnd, uint message, IntPtr wparam, IntPtr lparam)
    {
        if (message == WM_NCHITTEST) return new IntPtr(HTTRANSPARENT);
        if (message == WM_MOUSEACTIVATE) return new IntPtr(MA_NOACTIVATE);
        if (message == WM_ERASEBKGND) return new IntPtr(1); // No opaque GDI erase.
        return DefWindowProc(hwnd, message, wparam, lparam);
    }

    private int TintAlpha()=>Math.Clamp((int)Math.Round((100 - _config.GlassOpacity) * 2.55), 0, 255);
    internal void ApplyBackdrop()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        var dark = 1;
        DwmSetWindowAttribute(_hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        var rounded = DWMWCP_ROUND;
        var cornerHr = DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref rounded, sizeof(int));
        var fullGlass = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        int frameHr = DwmExtendFrameIntoClientArea(_hwnd, ref fullGlass);
        // Glass transparency + blur strength drive the acrylic tint alpha.
        var tintAlpha = TintAlpha();
        _lastTintAlpha = tintAlpha;
        var accent = new AccentPolicy
        {
            AccentState = ACCENT_ENABLE_ACRYLICBLURBEHIND,
            AccentFlags = 2,
            // ABGR: dark blue-charcoal tint, alpha from appearance settings.
            GradientColor = unchecked((tintAlpha << 24) | 0x2E2014)
        };
        IntPtr mem = Marshal.AllocHGlobal(Marshal.SizeOf<AccentPolicy>());
        bool succeeded = false;
        try
        {
            Marshal.StructureToPtr(accent, mem, false);
            var attribute = new CompositionAttributeData
            {
                Attribute = WCA_ACCENT_POLICY,
                Data = mem,
                SizeOfData = Marshal.SizeOf<AccentPolicy>()
            };
            succeeded = SetWindowCompositionAttribute(_hwnd, ref attribute);
            _renderer = "native-host-accent-acrylic win32=" + (succeeded ? 0 : Marshal.GetLastWin32Error());
        }
        finally { Marshal.FreeHGlobal(mem); }
        if (!succeeded && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
        {
            int backdrop = DWMSBT_TRANSIENTWINDOW;
            int hr = DwmSetWindowAttribute(_hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            succeeded = hr == 0;
            _renderer = "native-host-dwm-acrylic hr=0x" + unchecked((uint)hr).ToString("X8");
        }
        Trace($"backdrop-host=0x{_hwnd.ToInt64():X} overlay=0x{_foregroundHwnd.ToInt64():X} renderer={_renderer} success={succeeded} frame=0x{unchecked((uint)frameHr):X8} corners=0x{unchecked((uint)cornerHr):X8}");
    }

    internal void Sync(bool isDock, string edge, string? monitorDevice, Thickness inset)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        if (!_foreground.IsVisible || _foreground.WindowState == WindowState.Minimized || !GetWindowRect(_foregroundHwnd, out var rect))
        {
            Hide();
            return;
        }
        double scale = Native.GetDpiForWindow(_foregroundHwnd) / 96.0;
        int insetLeft = (int)Math.Round(inset.Left * scale), insetTop = (int)Math.Round(inset.Top * scale);
        int insetRight = (int)Math.Round(inset.Right * scale), insetBottom = (int)Math.Round(inset.Bottom * scale);
        int x = rect.Left + insetLeft;
        int y = rect.Top + insetTop;
        int width = Math.Max(1, rect.Right - rect.Left - insetLeft - insetRight);
        int height = Math.Max(1, rect.Bottom - rect.Top - insetTop - insetBottom);
        // Hide the native DWM rounded INSIDE corners past the monitor edge.
        // No SetWindowRgn: clipping the real HWND region can disable the compositor backdrop.
        if (isDock)
        {
            var screen = Forms.Screen.AllScreens.FirstOrDefault(s =>
                s.DeviceName.Equals(monitorDevice, StringComparison.OrdinalIgnoreCase))
                ?? Forms.Screen.FromHandle(_foregroundHwnd);
            // Do not leak 12px of native glass onto an adjacent physical monitor.
            var touchingRight = Forms.Screen.AllScreens.Any(s => s.DeviceName != screen.DeviceName &&
                s.Bounds.Left <= screen.Bounds.Right && s.Bounds.Right > screen.Bounds.Right &&
                s.Bounds.Top < rect.Bottom && s.Bounds.Bottom > rect.Top);
            var touchingLeft = Forms.Screen.AllScreens.Any(s => s.DeviceName != screen.DeviceName &&
                s.Bounds.Right >= screen.Bounds.Left && s.Bounds.Left < screen.Bounds.Left &&
                s.Bounds.Top < rect.Bottom && s.Bounds.Bottom > rect.Top);
            if (edge == "Right" && rect.Right >= screen.Bounds.Right - 2 && !touchingRight)
                width += 12;
            else if (edge == "Left" && rect.Left <= screen.Bounds.Left + 2 && !touchingLeft)
            {
                x -= 12;
                width += 12;
            }
        }
        bool boundsChanged = (uint)width != _lastWindowWidth || (uint)height != _lastWindowHeight;
        bool tintChanged = TintAlpha() != _lastTintAlpha;
        bool ok = SetWindowPos(_hwnd, _foregroundHwnd, x, y, width, height,
            SWP_NOACTIVATE | SWP_SHOWWINDOW);
        _visible = ok;
        _lastWindowWidth = (uint)width;
        _lastWindowHeight = (uint)height;
        if ((boundsChanged || tintChanged) && ok) ApplyBackdrop();
        if (!ok) Trace("host-sync FAILED win32=" + Marshal.GetLastWin32Error());
    }

    internal void Hide()
    {
        if (_hwnd != IntPtr.Zero && _visible) ShowWindow(_hwnd, SW_HIDE);
        _visible = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Hide();
        _disposed = true;
        if (_hwnd != IntPtr.Zero) DestroyWindow(_hwnd);
        _hwnd = IntPtr.Zero;
    }

    private static void Trace(string message)
    {
        if (Environment.GetEnvironmentVariable("HAMIRDOCK_ACRYLIC_TRACE") != "1") return;
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HamirWeb", "HamirDock");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "acrylic-debug.log"), DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
        }
        catch { }
    }
}
