using System.Diagnostics;
using Squads.Core.Hooks.Infrastructure;

namespace Squads.Core.Locations;

internal sealed class WindowsProcessSnapshotProvider : IWindowsProcessSnapshotProvider
{
    public IReadOnlyList<WindowsProcessSnapshot> GetProcesses()
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        return Process
            .GetProcesses()
            .Select(CreateSnapshot)
            .Where(snapshot => snapshot is not null)
            .Cast<WindowsProcessSnapshot>()
            .ToArray();
    }

    private static WindowsProcessSnapshot? CreateSnapshot(Process process)
    {
        using (process)
        {
            try
            {
                return new WindowsProcessSnapshot(
                    ProcessId: process.Id,
                    ParentProcessId: TryGetParentProcessId(process.Id),
                    ProcessName: TryReadProcessName(process),
                    ExecutablePath: TryReadExecutablePath(process));
            }
            catch
            {
                return null;
            }
        }
    }

    private static int? TryGetParentProcessId(int processId)
    {
        try
        {
            return ParentProcessResolver.GetParentPid(processId);
        }
        catch
        {
            return null;
        }
    }

    private static string? TryReadProcessName(Process process)
    {
        try
        {
            return process.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryReadExecutablePath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }
}
