namespace Squads.Core.Locations;

internal interface IWindowsProcessSnapshotProvider
{
    IReadOnlyList<WindowsProcessSnapshot> GetProcesses();
}
