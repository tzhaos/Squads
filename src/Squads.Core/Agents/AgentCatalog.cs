using Squads.Core.Contracts;

namespace Squads.Core.Agents;

internal sealed class AgentCatalog
{
    private static readonly AgentDescriptor[] Descriptors =
    [
        new AgentDescriptor(
            AgentIds.Codex,
            "Codex",
            [
                AgentCapability.RealtimeStatus,
                AgentCapability.Transcript,
                AgentCapability.Location,
                AgentCapability.Activation
            ]),
        new AgentDescriptor(
            AgentIds.Claude,
            "Claude",
            [
                AgentCapability.HookEvents,
                AgentCapability.Transcript,
                AgentCapability.Location,
                AgentCapability.Activation
            ])
    ];

    public AgentProjection[] Query()
    {
        return Descriptors
            .Select(descriptor => new AgentProjection(
                descriptor.AgentId,
                descriptor.DisplayName,
                descriptor.Capabilities))
            .ToArray();
    }

    public IReadOnlyList<AgentCapability> CapabilitiesFor(string agentId)
    {
        return Descriptors
            .FirstOrDefault(descriptor => string.Equals(
                descriptor.AgentId,
                agentId,
                StringComparison.OrdinalIgnoreCase))
            ?.Capabilities
            ?? [];
    }
}
