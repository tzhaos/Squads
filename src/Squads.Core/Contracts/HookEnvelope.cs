namespace Squads.Core.Contracts;

public sealed record HookEnvelope(
    string Provider,
    string? EventType,
    string? SessionId,
    string? Cwd,
    string? ToolName,
    string? Source,
    DateTimeOffset ReceivedAt);
