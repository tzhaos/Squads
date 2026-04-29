using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Squads.Core.Hooks.Infrastructure;

internal static class ParentProcessResolver
{
    public static int? GetParentPid(int processId)
    {
        using var process = Process.GetProcessById(processId);
        var status = NtQueryInformationProcess(
            process.Handle,
            processInformationClass: 0,
            out var information,
            Marshal.SizeOf<ProcessBasicInformation>(),
            out _);

        return status == 0 ? information.InheritedFromUniqueProcessId.ToInt32() : null;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(
        IntPtr processHandle,
        int processInformationClass,
        out ProcessBasicInformation processInformation,
        int processInformationLength,
        out int returnLength);

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public IntPtr Reserved1;
        public IntPtr PebBaseAddress;
        public IntPtr Reserved2;
        public IntPtr Reserved3;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }
}
