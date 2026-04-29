using Squads.Core.Agents;
using Squads.Core.Contracts;

namespace Squads.Core.Monitor.Sessions;

internal sealed class SessionProjectionMapper(AgentCatalog agents)
{
    public SessionProjection[] Project(IEnumerable<SessionState> sessions)
    {
        return sessions
            .Select(Project)
            .ToArray();
    }

    private SessionProjection Project(SessionState session)
    {
        return new SessionProjection(
            AgentId: session.AgentId,
            ExternalSessionId: session.ExternalSessionId,
            Title: session.Title,
            Phase: session.Phase,
            CurrentAction: session.CurrentAction,
            Cwd: session.Cwd,
            SourcePath: session.SourcePath,
            Location: session.Location,
            CandidateLocations: session.CandidateLocations,
            Capabilities: agents.CapabilitiesFor(session.AgentId),
            LastActivity: session.LastActivity);
    }
}
