namespace Squads.Core.Monitor.Claude;

internal sealed record ClaudeSessionState(
    string SessionId,
    int ProcessId,
    string? WorkingDirectory,
    string? Kind,
    string? Entrypoint,
    DateTimeOffset StartedAt,
    string SessionFilePath,
    string? TranscriptPath);
