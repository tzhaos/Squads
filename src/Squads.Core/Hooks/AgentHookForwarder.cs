using Squads.Core.Hooks.Application;
using Squads.Core.Hooks.Configuration;

namespace Squads.Core.Hooks;

public static class AgentHookForwarder
{
    public static Task<int> RunAsync(AgentHookOptions options)
    {
        return HookForwardingApplication.RunAsync(options);
    }
}
