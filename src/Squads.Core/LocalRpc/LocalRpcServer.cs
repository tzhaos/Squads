using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Squads.Core.Agents;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;
using StreamJsonRpc;

namespace Squads.Core.LocalRpc;

internal sealed class LocalRpcServer(
    ILogger<LocalRpcServer> logger,
    AgentCatalog agents,
    LocalHookConnector hooks,
    SessionStore sessions,
    SessionProjectionMapper projections,
    LocalRpcSessionSubscriptionHub subscriptions,
    SessionLocationActivationService locationActivation) : BackgroundService
{
    private HttpListener? listener;
    private LocalRpcRuntimeInfo? runtime;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var port = ReserveLoopbackPort();
        var url = $"ws://127.0.0.1:{port}/squads";
        runtime = LocalRpcRuntimeFile.Create(url);

        listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        LocalRpcRuntimeFile.Write(runtime);
        logger.LogInformation("Squads local RPC listening on {Url}", runtime.Url);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var context = await listener.GetContextAsync().WaitAsync(stoppingToken);
                _ = Task.Run(() => HandleContextAsync(context, runtime, stoppingToken), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            listener.Stop();
            LocalRpcRuntimeFile.Delete(runtime);
        }
    }

    private async Task HandleContextAsync(
        HttpListenerContext context,
        LocalRpcRuntimeInfo runtimeInfo,
        CancellationToken cancellationToken)
    {
        if (!IsAuthorizedWebSocketRequest(context, runtimeInfo))
        {
            context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
            context.Response.Close();
            return;
        }

        try
        {
            var webSocketContext = await context.AcceptWebSocketAsync(subProtocol: null);
            using var handler = new WebSocketMessageHandler(
                webSocketContext.WebSocket,
                LocalRpcMessageFormatter.Create(),
                1024 * 1024);
            var endpoint = new LocalRpcEndpoint(
                agents,
                hooks,
                sessions,
                projections,
                subscriptions,
                locationActivation);
            using var rpc = new JsonRpc(handler, endpoint);
            endpoint.Attach(rpc);
            rpc.StartListening();
            try
            {
                await rpc.Completion.WaitAsync(cancellationToken);
            }
            finally
            {
                subscriptions.Unsubscribe(rpc);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Local RPC connection failed");
        }
    }

    private static bool IsAuthorizedWebSocketRequest(
        HttpListenerContext context,
        LocalRpcRuntimeInfo runtimeInfo)
    {
        return context.Request.IsWebSocketRequest
            && string.Equals(context.Request.Url?.AbsolutePath, "/squads", StringComparison.Ordinal)
            && string.Equals(context.Request.QueryString["token"], runtimeInfo.AuthToken, StringComparison.Ordinal);
    }

    private static int ReserveLoopbackPort()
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
