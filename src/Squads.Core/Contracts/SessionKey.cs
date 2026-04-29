namespace Squads.Core.Contracts;

public sealed record SessionKey(
    string AgentId,
    string ExternalSessionId);
