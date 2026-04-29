using Squads.Core.Hooks.Application;
using Squads.Core.Hooks.Configuration;

namespace Squads.Core.Hooks;

public static class CodexHookForwarder
{
    public static Task<int> RunAsync(CodexHookOptions options)
    {
        return HookForwardingApplication.RunAsync(options);
    }
}
