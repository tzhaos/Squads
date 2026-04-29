namespace Squads.Core.Contracts;

public sealed record AgentSessionEvent(
    SessionKey Key,
    string AgentId,
    string ExternalSessionId,
    string Provider,
    AgentSessionEventKind Kind,
    AgentSessionEventSource Source,
    SessionPhase? Phase,
    string? Cwd,
    string? Title,
    string? Preview,
    string? CurrentAction,
    string? CurrentToolName,
    DateTimeOffset? CurrentActionUpdatedAt,
    string? LastEvent,
    string? LastToolName,
    string? SourcePath,
    SessionLocation? Location,
    IReadOnlyList<SessionLocation> CandidateLocations,
    SessionLocationHint? LocationHint,
    DateTimeOffset? CreatedAt,
    DateTimeOffset ObservedAt);
