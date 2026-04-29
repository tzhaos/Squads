using System.Runtime.InteropServices;
using Squads.Core.Contracts;

namespace Squads.Core.Locations;

internal sealed class WindowsSessionLocationActivator : ISessionLocationActivator
{
    private const int ShowRestore = 9;

    public bool CanActivate(SessionLocation location)
    {
        return IsNonZero(location.WindowHandle) || IsPositiveProcessId(location.ProcessId);
    }

    public Task<SessionLocationActivationResult> ActivateAsync(
        SessionLocation location,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var windowHandle = IsNonZero(location.WindowHandle)
            ? new IntPtr(location.WindowHandle!.Value)
            : FindMainWindow(location.ProcessId);
        if (!IsNonZero(windowHandle))
        {
            return Task.FromResult(new SessionLocationActivationResult(
                Success: false,
                Message: "No activatable window was found for the session location."));
        }

        ShowWindow(windowHandle!.Value, ShowRestore);
        var activated = SetForegroundWindow(windowHandle.Value);
        return Task.FromResult(new SessionLocationActivationResult(
            Success: activated,
            Message: activated
                ? "Session location activated."
                : "Windows rejected the foreground activation request."));
    }

    private static nint? FindMainWindow(int? processId)
    {
        if (!IsPositiveProcessId(processId))
        {
            return null;
        }

        nint? result = null;
        EnumWindows((windowHandle, _) =>
        {
            GetWindowThreadProcessId(windowHandle, out var windowProcessId);
            if (windowProcessId == processId && IsWindowVisible(windowHandle))
            {
                result = windowHandle;
                return false;
            }

            return true;
        }, nint.Zero);

        return result;
    }

    private static bool IsNonZero(nint? value)
    {
        return value is not null && value.Value != nint.Zero;
    }

    private static bool IsNonZero(long? value)
    {
        return value is not null && value.Value != 0;
    }

    private static bool IsPositiveProcessId(int? value)
    {
        return value is > 0;
    }

    private delegate bool EnumWindowsProc(nint windowHandle, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint windowHandle);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint windowHandle, out int processId);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint windowHandle, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint windowHandle);
}
