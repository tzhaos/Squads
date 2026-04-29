namespace Squads.Core.Locations;

internal sealed class StaticWindowsProcessSnapshotProvider(
    IReadOnlyList<WindowsProcessSnapshot> processes) : IWindowsProcessSnapshotProvider
{
    public IReadOnlyList<WindowsProcessSnapshot> GetProcesses()
    {
        return processes;
    }
}
