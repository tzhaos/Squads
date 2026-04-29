namespace Squads.Core.Contracts;

public sealed record SessionProjection(
    string AgentId,
    string ExternalSessionId,
    string? Title,
    SessionPhase Phase,
    string? CurrentAction,
    string? Cwd,
    string? TranscriptReference,
    SessionLocation? Location,
    IReadOnlyList<SessionLocation> CandidateLocations,
    IReadOnlyList<AgentCapability> Capabilities,
    DateTimeOffset LastActivity);
