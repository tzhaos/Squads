using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Squads.Core.Monitor;
using Squads.Desktop.Island.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace Squads.Desktop.Island;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    private static readonly int HostPadding = 0;
    private double hostRasterizationScale = 1;
    private readonly CancellationTokenSource monitorTokenSource = new();
    private Window? window;
    private IntPtr windowHandle;
    private TrayIconService? trayIcon;
    private Task? monitorTask;
    private DispatcherQueueTimer? topmostPolicyTimer;
    private bool islandVisibleRequested;

    /// <summary>
    /// Initializes the singleton application object.  This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Invoked when the application is launched normally by the end user.  Other entry points
    /// will be used such as when the application is launched to open a specific file.
    /// </summary>
    /// <param name="e">Details about the launch request and process.</param>
    protected override void OnLaunched(LaunchActivatedEventArgs e)
    {
        monitorTask = Task.Run(
            () => SquadsMonitor.RunAsync([], monitorTokenSource.Token),
            CancellationToken.None);
        trayIcon = new TrayIconService(ExitApplication);

        window ??= new Window
        {
            Title = "Squads Island"
        };
        window.ExtendsContentIntoTitleBar = true;
        window.SystemBackdrop = null;
        window.Activated += OnWindowActivated;

        if (window.Content is not Frame rootFrame)
        {
            rootFrame = new Frame
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 5, 5, 5))
            };
            rootFrame.NavigationFailed += OnNavigationFailed;
            window.Content = rootFrame;
        }

        _ = rootFrame.Navigate(typeof(MainPage), e.Arguments);
        ConfigureFloatingWindow(window);
        window.Activate();
        NativeWindowInterop.ConfigureIslandWindow(windowHandle);
        StartTopmostPolicyTimer();
        SetIslandWindowVisible(false);
    }

    /// <summary>
    /// Invoked when Navigation to a certain page fails.
    /// </summary>
    /// <param name="sender">The Frame which failed navigation.</param>
    /// <param name="e">Details about the navigation failure.</param>
    private static void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
    {
        throw new InvalidOperationException("Failed to load Page " + e.SourcePageType.FullName);
    }

    private static void ConfigureFloatingWindow(Window targetWindow)
    {
        var hwnd = WindowNative.GetWindowHandle(targetWindow);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        ((App)Current).windowHandle = hwnd;
        var appWindow = AppWindow.GetFromWindowId(windowId);
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = true;
            presenter.IsAlwaysOnTop = true;
        }

        var workArea = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary).WorkArea;
        const double width = 400;
        const double height = 48;
        var scale = NativeWindowInterop.GetDpiScale(hwnd);
        ((App)Current).hostRasterizationScale = scale;
        var hostWidth = ToPhysicalPixels(width + HostPadding * 2, scale);
        var hostHeight = ToPhysicalPixels(height + HostPadding * 2, scale);
        var x = workArea.X + (workArea.Width - hostWidth) / 2;
        var y = workArea.Y + Math.Max(16, (int)(workArea.Height * 0.035));

        appWindow.MoveAndResize(new RectInt32(x, y, hostWidth, hostHeight));
        NativeWindowInterop.RefreshFrame(((App)Current).windowHandle);
        if (HostPadding > 0)
        {
            NativeWindowInterop.ConfigureHitTestPassthrough(
                ((App)Current).windowHandle,
                ToPhysicalPixels(HostPadding, scale),
                ToPhysicalPixels(HostPadding, scale),
                ToPhysicalPixels(width, scale),
                ToPhysicalPixels(height, scale));
        }
    }

    public void SetHostRasterizationScale(double scale)
    {
        if (scale <= 0)
        {
            return;
        }

        hostRasterizationScale = scale;
    }

    public void ResizeIslandWindow(double logicalWidth, double logicalHeight)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return;
        }

        var windowId = Win32Interop.GetWindowIdFromWindow(windowHandle);
        var appWindow = AppWindow.GetFromWindowId(windowId);
        var displayArea = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary);
        var workArea = displayArea.WorkArea;
        var scale = hostRasterizationScale > 0
            ? hostRasterizationScale
            : NativeWindowInterop.GetDpiScale(windowHandle);
        var islandWidth = Math.Clamp(
            ToPhysicalPixels(logicalWidth, scale),
            ToPhysicalPixels(240, scale),
            Math.Max(ToPhysicalPixels(240, scale), workArea.Width - ToPhysicalPixels(HostPadding * 2, scale)));
        var islandHeight = Math.Clamp(
            ToPhysicalPixels(logicalHeight, scale),
            ToPhysicalPixels(32, scale),
            Math.Max(ToPhysicalPixels(32, scale), workArea.Height - ToPhysicalPixels(HostPadding * 2, scale)));
        var padding = ToPhysicalPixels(HostPadding, scale);
        var width = islandWidth + padding * 2;
        var height = islandHeight + padding * 2;
        var x = workArea.X + (workArea.Width - width) / 2;
        var y = workArea.Y + Math.Max(16, (int)(workArea.Height * 0.035));
        appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        NativeWindowInterop.RefreshFrame(windowHandle);
        if (HostPadding > 0)
        {
            NativeWindowInterop.ConfigureHitTestPassthrough(
                windowHandle,
                padding,
                padding,
                islandWidth,
                islandHeight);
        }
    }

    private static int ToPhysicalPixels(double logicalPixels, double scale)
    {
        return Math.Max(0, (int)Math.Ceiling(logicalPixels * scale));
    }

    public void SetIslandWindowVisible(bool visible)
    {
        islandVisibleRequested = visible;
        ApplyTopmostPolicy();
    }

    public bool IsPointerPressedOutsideIslandWindow()
    {
        return windowHandle != IntPtr.Zero
            && NativeWindowInterop.IsLeftButtonDownOutside(windowHandle);
    }

    public bool IsPointerInsideIslandWindow()
    {
        return windowHandle != IntPtr.Zero
            && NativeWindowInterop.IsCursorInside(windowHandle);
    }

    public bool IsPointerPressed()
    {
        return NativeWindowInterop.IsLeftButtonDown();
    }

    private void StartTopmostPolicyTimer()
    {
        topmostPolicyTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        topmostPolicyTimer.Interval = TimeSpan.FromSeconds(1);
        topmostPolicyTimer.Tick += (_, _) => ApplyTopmostPolicy();
        topmostPolicyTimer.Start();
    }

    private void ApplyTopmostPolicy()
    {
        if (windowHandle != IntPtr.Zero)
        {
            var blockedByFullscreen = NativeWindowInterop.IsForegroundFullscreen(windowHandle);
            var visible = islandVisibleRequested && !blockedByFullscreen;
            NativeWindowInterop.SetVisible(windowHandle, visible);
            NativeWindowInterop.SetTopmost(windowHandle, visible);
        }
    }

    private void ExitApplication()
    {
        monitorTokenSource.Cancel();
        topmostPolicyTimer?.Stop();
        trayIcon?.Dispose();
        Exit();
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs e)
    {
        if (e.WindowActivationState != WindowActivationState.Deactivated)
        {
            return;
        }

        if (window?.Content is Frame { Content: MainPage page })
        {
            page.CollapseFromOutside();
        }
    }
}
