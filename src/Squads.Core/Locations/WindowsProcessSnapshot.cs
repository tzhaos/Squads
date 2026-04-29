namespace Squads.Core.Locations;

public sealed record WindowsProcessSnapshot(
    int ProcessId,
    int? ParentProcessId,
    string? ProcessName,
    string? ExecutablePath);
