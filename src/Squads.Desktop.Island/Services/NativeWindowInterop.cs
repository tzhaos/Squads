using System.Runtime.InteropServices;

namespace Squads.Desktop.Island.Services;

internal static class NativeWindowInterop
{
    public const int TransparentColorRed = 1;
    public const int TransparentColorGreen = 2;
    public const int TransparentColorBlue = 3;

    private const int GwlExStyle = -20;
    private const int GwlStyle = -16;
    private const int GwlWndProc = -4;
    private const int SwHide = 0;
    private const int SwShowNoActivate = 4;
    private const int WmNcHitTest = 0x0084;
    private const int HtTransparent = -1;
    private const int VkLButton = 0x01;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpFrameChanged = 0x0020;
    private const long WsExToolWindow = 0x00000080;
    private const long WsCaption = 0x00C00000;
    private const long WsThickFrame = 0x00040000;
    private const long WsSysMenu = 0x00080000;
    private const long WsMinimizeBox = 0x00020000;
    private const long WsMaximizeBox = 0x00010000;
    private const long WsPopup = unchecked((long)0x80000000);
    private const uint MonitorDefaultToNearest = 0x00000002;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwcpRound = 2;
    private static readonly IntPtr HwndTopmost = new(-1);
    private static readonly IntPtr HwndNoTopmost = new(-2);
    private static readonly Dictionary<IntPtr, HitTestState> HitTestStates = [];
    private static readonly WndProc HitTestWndProc = HitTestWindowProc;

    public static void ConfigureIslandWindow(IntPtr hwnd)
    {
        var style = GetWindowLongPtr(hwnd, GwlExStyle);
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style.ToInt64() | WsExToolWindow));
        var windowStyle = GetWindowLongPtr(hwnd, GwlStyle).ToInt64();
        windowStyle &= ~(WsCaption | WsThickFrame | WsSysMenu | WsMinimizeBox | WsMaximizeBox);
        windowStyle |= WsPopup;
        SetWindowLongPtr(hwnd, GwlStyle, new IntPtr(windowStyle));
        SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoZOrder | SwpFrameChanged);
        SuppressDwmChrome(hwnd);
        SetTopmost(hwnd, true);
    }

    public static void ConfigureHitTestPassthrough(
        IntPtr hwnd,
        int islandLeft,
        int islandTop,
        int islandWidth,
        int islandHeight)
    {
        if (!HitTestStates.TryGetValue(hwnd, out var state))
        {
            state = new HitTestState
            {
                OriginalWndProc = SetWindowLongPtr(hwnd, GwlWndProc, Marshal.GetFunctionPointerForDelegate(HitTestWndProc))
            };
            HitTestStates[hwnd] = state;
        }

        state.IslandRect = new Rect
        {
            Left = islandLeft,
            Top = islandTop,
            Right = islandLeft + islandWidth,
            Bottom = islandTop + islandHeight
        };
    }

    public static void RefreshFrame(IntPtr hwnd)
    {
        SetWindowPos(
            hwnd,
            IntPtr.Zero,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoZOrder);
        SuppressDwmChrome(hwnd);
    }

    public static double GetDpiScale(IntPtr hwnd)
    {
        var dpi = GetDpiForWindow(hwnd);
        return dpi == 0 ? 1 : dpi / 96d;
    }

    public static void SetTopmost(IntPtr hwnd, bool topmost)
    {
        SetWindowPos(
            hwnd,
            topmost ? HwndTopmost : HwndNoTopmost,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize);
    }

    public static bool IsForegroundFullscreen(IntPtr ownHwnd)
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || foreground == ownHwnd)
        {
            return false;
        }

        if (!GetWindowRect(foreground, out var windowRect))
        {
            return false;
        }

        var monitor = MonitorFromWindow(foreground, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            return false;
        }

        var monitorInfo = new MonitorInfo
        {
            cbSize = Marshal.SizeOf<MonitorInfo>()
        };
        if (!GetMonitorInfo(monitor, ref monitorInfo))
        {
            return false;
        }

        return windowRect.Left <= monitorInfo.rcMonitor.Left
            && windowRect.Top <= monitorInfo.rcMonitor.Top
            && windowRect.Right >= monitorInfo.rcMonitor.Right
            && windowRect.Bottom >= monitorInfo.rcMonitor.Bottom;
    }

    public static bool IsLeftButtonDownOutside(IntPtr hwnd)
    {
        if (!IsLeftButtonDown())
        {
            return false;
        }

        if (!GetCursorPos(out var point) || !GetWindowRect(hwnd, out var windowRect))
        {
            return false;
        }

        return point.X < windowRect.Left
            || point.X >= windowRect.Right
            || point.Y < windowRect.Top
            || point.Y >= windowRect.Bottom;
    }

    public static bool IsCursorInside(IntPtr hwnd)
    {
        if (!GetCursorPos(out var point) || !GetWindowRect(hwnd, out var windowRect))
        {
            return false;
        }

        return point.X >= windowRect.Left
            && point.X < windowRect.Right
            && point.Y >= windowRect.Top
            && point.Y < windowRect.Bottom;
    }

    public static bool IsLeftButtonDown()
    {
        return (GetAsyncKeyState(VkLButton) & 0x8000) != 0;
    }

    public static void SetVisible(IntPtr hwnd, bool visible)
    {
        ShowWindow(hwnd, visible ? SwShowNoActivate : SwHide);
    }

    private static IntPtr HitTestWindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == WmNcHitTest && HitTestStates.TryGetValue(hwnd, out var state))
        {
            var point = new Point
            {
                X = unchecked((short)(lParam.ToInt64() & 0xFFFF)),
                Y = unchecked((short)((lParam.ToInt64() >> 16) & 0xFFFF))
            };
            ScreenToClient(hwnd, ref point);
            if (point.X < state.IslandRect.Left
                || point.X >= state.IslandRect.Right
                || point.Y < state.IslandRect.Top
                || point.Y >= state.IslandRect.Bottom)
            {
                return new IntPtr(HtTransparent);
            }
        }

        return HitTestStates.TryGetValue(hwnd, out var hitTestState)
            ? CallWindowProc(hitTestState.OriginalWndProc, hwnd, message, wParam, lParam)
            : DefWindowProc(hwnd, message, wParam, lParam);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hwnd, int command);

    [DllImport("user32.dll")]
    private static extern IntPtr CallWindowProc(
        IntPtr previousWndProc,
        IntPtr hwnd,
        uint message,
        IntPtr wParam,
        IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hwnd,
        IntPtr hwndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo monitorInfo);

    private static void SuppressDwmChrome(IntPtr hwnd)
    {
        var darkMode = 1;
        _ = DwmSetWindowAttribute(
            hwnd,
            DwmwaUseImmersiveDarkMode,
            ref darkMode,
            sizeof(int));

        var cornerPreference = DwmwcpRound;
        _ = DwmSetWindowAttribute(
            hwnd,
            DwmwaWindowCornerPreference,
            ref cornerPreference,
            sizeof(int));

        var borderColor = ColorRef(5, 5, 5);
        _ = DwmSetWindowAttribute(
            hwnd,
            DwmwaBorderColor,
            ref borderColor,
            sizeof(int));

        var captionColor = ColorRef(5, 5, 5);
        _ = DwmSetWindowAttribute(
            hwnd,
            DwmwaCaptionColor,
            ref captionColor,
            sizeof(int));
    }

    private static int ColorRef(byte red, byte green, byte blue)
    {
        return red | (green << 8) | (blue << 16);
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        ref int attributeValue,
        int attributeSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
    }

    private sealed class HitTestState
    {
        public required IntPtr OriginalWndProc { get; init; }

        public Rect IslandRect { get; set; }
    }

    private delegate IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
