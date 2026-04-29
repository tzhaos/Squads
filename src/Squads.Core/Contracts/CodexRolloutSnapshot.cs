namespace Squads.Core.Contracts;

public sealed record CodexRolloutSnapshot(
    string ExternalSessionId,
    string? Cwd,
    string? Title,
    string? Preview,
    string? CurrentAction,
    string? CurrentToolName,
    DateTimeOffset? CurrentActionUpdatedAt,
    string? LastEvent,
    string? LastToolName,
    SessionPhase Phase,
    string SourcePath,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivity);
