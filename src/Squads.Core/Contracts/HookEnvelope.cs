namespace Squads.Core.Contracts;

public sealed record HookEnvelope(
    string Provider,
    string? EventType,
    string? ExternalSessionId,
    string? Cwd,
    string? Title,
    string? ToolName,
    string? Source,
    string? SourcePath,
    SessionLocation? Location,
    IReadOnlyList<SessionLocation> CandidateLocations,
    DateTimeOffset ReceivedAt);
