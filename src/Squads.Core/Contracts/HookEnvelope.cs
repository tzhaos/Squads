namespace Squads.Core.Contracts;

public sealed record HookEnvelope(
    string Provider,
    string? EventType,
    string? ExternalSessionId,
    string? Cwd,
    string? ToolName,
    string? Source,
    SessionLocation? Location,
    IReadOnlyList<SessionLocation> CandidateLocations,
    DateTimeOffset ReceivedAt);
