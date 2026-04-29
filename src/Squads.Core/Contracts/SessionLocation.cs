namespace Squads.Core.Contracts;

public sealed record SessionLocation(
    SessionLocationKind Kind,
    int? ProcessId,
    long? WindowHandle,
    string? ProcessName,
    string? ExecutablePath,
    string? WindowTitle,
    string? WorkingDirectory,
    string? AppUserModelId,
    string? TerminalProfile,
    string? TerminalSessionId,
    SessionLocationConfidence Confidence,
    string? Reason,
    DateTimeOffset ObservedAt);
