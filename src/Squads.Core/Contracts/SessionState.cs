namespace Squads.Core.Contracts;

public sealed record SessionState(
    string SessionId,
    string Provider,
    SessionPhase Phase,
    string? Cwd,
    string? Title,
    string? Preview,
    string? CurrentAction,
    string? CurrentToolName,
    DateTimeOffset? CurrentActionUpdatedAt,
    string? LastEvent,
    string? LastToolName,
    string? SourcePath,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivity);
