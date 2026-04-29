using Squads.Core.Contracts;

namespace Squads.Core.Agents;

internal interface IAgentEventSink
{
    void Publish(AgentSessionEvent sessionEvent);
}
