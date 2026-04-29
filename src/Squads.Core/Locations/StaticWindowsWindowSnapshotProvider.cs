namespace Squads.Core.Locations;

internal sealed class StaticWindowsWindowSnapshotProvider(
    IReadOnlyList<WindowsWindowSnapshot> windows) : IWindowsWindowSnapshotProvider
{
    public IReadOnlyList<WindowsWindowSnapshot> GetWindows()
    {
        return windows;
    }
}
