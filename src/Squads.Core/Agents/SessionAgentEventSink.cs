using Squads.Core.Contracts;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Agents;

internal sealed class SessionAgentEventSink(SessionStore sessions) : IAgentEventSink
{
    public void Publish(AgentSessionEvent sessionEvent)
    {
        sessions.Apply(sessionEvent);
    }
}
