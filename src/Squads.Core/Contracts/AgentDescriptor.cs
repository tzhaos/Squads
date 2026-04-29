namespace Squads.Core.Contracts;

public sealed record AgentDescriptor(
    string AgentId,
    string DisplayName,
    IReadOnlyList<AgentCapability> Capabilities);
