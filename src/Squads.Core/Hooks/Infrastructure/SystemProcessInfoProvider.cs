using System.Diagnostics;
using Squads.Core.Contracts;

namespace Squads.Core.Hooks.Infrastructure;

internal static class SystemProcessInfoProvider
{
    public static HookProcessInfo GetCurrent(string[] args)
    {
        using var process = Process.GetCurrentProcess();
        return new HookProcessInfo(
            Pid: Environment.ProcessId,
            ParentPid: TryGetParentPid(process),
            ProcessName: process.ProcessName,
            ExecutablePath: Environment.ProcessPath,
            Arguments: args);
    }

    private static int? TryGetParentPid(Process process)
    {
        try
        {
            return ParentProcessResolver.GetParentPid(process.Id);
        }
        catch
        {
            return null;
        }
    }
}
