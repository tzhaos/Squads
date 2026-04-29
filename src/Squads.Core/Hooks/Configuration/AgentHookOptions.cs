namespace Squads.Core.Hooks.Configuration;

public sealed record AgentHookOptions(
    string AgentId,
    string Source,
    int TimeoutMs,
    bool Debug,
    bool Strict,
    bool DryRun)
{
    public const int DefaultTimeoutMs = 1500;

    public static bool DebugFromEnvironment(string agentId)
    {
        return ReadBool($"SQUADS_{agentId.ToUpperInvariant()}_HOOK_DEBUG")
            || ReadBool("SQUADS_HOOK_DEBUG");
    }

    private static bool ReadBool(string variableName)
    {
        var configured = Environment.GetEnvironmentVariable(variableName);
        return configured is not null
            && (configured.Equals("1", StringComparison.OrdinalIgnoreCase)
                || configured.Equals("true", StringComparison.OrdinalIgnoreCase)
                || configured.Equals("yes", StringComparison.OrdinalIgnoreCase));
    }
}
