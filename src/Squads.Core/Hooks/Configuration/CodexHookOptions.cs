using Squads.Core.Monitor.Configuration;

namespace Squads.Core.Hooks.Configuration;

public sealed record CodexHookOptions(
    string Source,
    string PipeName,
    int TimeoutMs,
    bool Debug,
    bool Strict,
    bool DryRun)
{
    public const string DefaultSource = "codex";
    public const int DefaultTimeoutMs = 1500;
    public const string PipeNameEnvironmentVariable = "SQUADS_CODEX_HOOK_PIPE_NAME";
    public static string DefaultPipeName => MonitorDefaults.HookPipeName;

    public static string PipeNameFromEnvironment()
    {
        var configured = Environment.GetEnvironmentVariable(PipeNameEnvironmentVariable);
        return string.IsNullOrWhiteSpace(configured)
            ? DefaultPipeName
            : configured;
    }

    public static bool DebugFromEnvironment()
    {
        var configured = Environment.GetEnvironmentVariable("SQUADS_CODEX_HOOK_DEBUG");
        return configured is not null
            && (configured.Equals("1", StringComparison.OrdinalIgnoreCase)
                || configured.Equals("true", StringComparison.OrdinalIgnoreCase)
                || configured.Equals("yes", StringComparison.OrdinalIgnoreCase));
    }
}
