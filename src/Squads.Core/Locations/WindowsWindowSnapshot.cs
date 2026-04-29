namespace Squads.Core.Locations;

public sealed record WindowsWindowSnapshot(
    nint WindowHandle,
    int ProcessId,
    string? Title,
    string? ClassName);
