using System.Net;
using System.Net.Sockets;

namespace Squads.Core.Monitor.Codex;

internal sealed record CodexAppServerOptions(
    string? Command,
    TimeSpan ThreadListRefreshInterval)
{
    public static CodexAppServerOptions FromEnvironment()
    {
        return new CodexAppServerOptions(
            Environment.GetEnvironmentVariable("SQUADS_CODEX_COMMAND"),
            TimeSpan.FromSeconds(15));
    }

    public static int ReserveLoopbackPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }
}
