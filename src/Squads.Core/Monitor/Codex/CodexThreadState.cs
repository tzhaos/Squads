namespace Squads.Core.Monitor.Codex;

internal sealed record CodexThreadState(
    string ThreadId,
    string? Title,
    string? WorkingDirectory,
    string? Source,
    string? TranscriptPath,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
