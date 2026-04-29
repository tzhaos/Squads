using System.Runtime.InteropServices;
using System.Text;

namespace Squads.Core.Locations;

internal sealed class WindowsWindowSnapshotProvider : IWindowsWindowSnapshotProvider
{
    public IReadOnlyList<WindowsWindowSnapshot> GetWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        var windows = new List<WindowsWindowSnapshot>();
        EnumWindows((windowHandle, _) =>
        {
            if (!IsWindowVisible(windowHandle))
            {
                return true;
            }

            GetWindowThreadProcessId(windowHandle, out var processId);
            if (processId <= 0)
            {
                return true;
            }

            windows.Add(new WindowsWindowSnapshot(
                WindowHandle: windowHandle,
                ProcessId: processId,
                Title: ReadWindowText(windowHandle),
                ClassName: ReadClassName(windowHandle)));

            return true;
        }, nint.Zero);

        return windows;
    }

    private static string? ReadWindowText(nint windowHandle)
    {
        var length = GetWindowTextLength(windowHandle);
        if (length <= 0)
        {
            return null;
        }

        var builder = new StringBuilder(length + 1);
        var read = GetWindowText(windowHandle, builder, builder.Capacity);
        return read <= 0 ? null : builder.ToString();
    }

    private static string? ReadClassName(nint windowHandle)
    {
        var builder = new StringBuilder(256);
        var read = GetClassName(windowHandle, builder, builder.Capacity);
        return read <= 0 ? null : builder.ToString();
    }

    private delegate bool EnumWindowsProc(nint windowHandle, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint windowHandle);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint windowHandle, out int processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint windowHandle, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(nint windowHandle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint windowHandle, StringBuilder className, int maxCount);
}
