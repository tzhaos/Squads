namespace Squads.Core.Monitor.Configuration;

internal static class MonitorDefaults
{
    public const string ListenUrl = "http://127.0.0.1:41242";
    public const string HookPath = "/hook";
    public const string HookEndpointUrl = ListenUrl + HookPath;
}
