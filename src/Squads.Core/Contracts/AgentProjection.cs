namespace Squads.Core.Contracts;

public sealed record AgentProjection(
    string AgentId,
    string DisplayName,
    IReadOnlyList<AgentCapability> Capabilities);
