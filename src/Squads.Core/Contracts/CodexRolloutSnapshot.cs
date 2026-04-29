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
    SessionLocation? Location,
    IReadOnlyList<SessionLocation> CandidateLocations,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivity);
