namespace Squads.Core.Contracts;

public sealed record SessionState(
    SessionKey Key,
    string AgentId,
    string ExternalSessionId,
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
    AgentSessionEventSource Source,
    string? SourcePath,
    SessionLocation? Location,
    IReadOnlyList<SessionLocation> CandidateLocations,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivity);
