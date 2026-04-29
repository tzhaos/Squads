using Squads.Core.Monitor.Configuration;

namespace Squads.Core.Hooks.Configuration;

public sealed record CodexHookOptions(
    string Source,
    Uri Endpoint,
    int TimeoutMs,
    bool Debug,
    bool Strict,
    bool DryRun)
{
    public const string DefaultSource = "codex";
    public const int DefaultTimeoutMs = 1500;
    public static readonly Uri DefaultEndpoint = new(MonitorDefaults.HookEndpointUrl);

    public static Uri EndpointFromEnvironment()
    {
        var configured = Environment.GetEnvironmentVariable("SQUADS_MONITOR_HOOK_ENDPOINT");
        return Uri.TryCreate(configured, UriKind.Absolute, out var endpoint)
            ? endpoint
            : DefaultEndpoint;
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
