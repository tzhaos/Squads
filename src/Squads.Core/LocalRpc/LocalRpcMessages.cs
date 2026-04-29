using Squads.Core.Contracts;

namespace Squads.Core.LocalRpc;

public static class LocalRpcMethods
{
    public const string AgentEvent = "agent.event";
    public const string AgentsQuery = "agents.query";
    public const string SessionsQuery = "sessions.query";
    public const string SessionsSubscribe = "sessions.subscribe";
    public const string SessionsChanged = "sessions.changed";
    public const string SessionLocationQuery = "session.location.query";
    public const string SessionLocationActivate = "session.location.activate";
}

public sealed record LocalRpcSessionQuery(bool IncludeInactive);

public sealed record LocalRpcAgentQuery;

public sealed record LocalRpcSessionsChanged(
    IReadOnlyList<SessionProjection> Sessions);

public sealed record LocalRpcSessionLocationActivateRequest(
    string AgentId,
    string ExternalSessionId);
