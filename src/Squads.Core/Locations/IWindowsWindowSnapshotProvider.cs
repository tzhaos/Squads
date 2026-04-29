namespace Squads.Core.Locations;

internal interface IWindowsWindowSnapshotProvider
{
    IReadOnlyList<WindowsWindowSnapshot> GetWindows();
}
