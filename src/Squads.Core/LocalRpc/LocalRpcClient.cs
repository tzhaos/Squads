using System.Net.WebSockets;
using Squads.Core.Contracts;
using Squads.Core.Locations;
using StreamJsonRpc;

namespace Squads.Core.LocalRpc;

public sealed class LocalRpcClient(string? runtimeFilePath, TimeSpan timeout)
{
    public async Task<LocalRpcDeliveryResult> SendAgentEventAsync(HookDeliveryEnvelope envelope)
    {
        try
        {
            await InvokeAsync<string>(LocalRpcMethods.AgentEvent, envelope);
            return LocalRpcDeliveryResult.Success;
        }
        catch (Exception ex)
        {
            return LocalRpcDeliveryResult.Failure(ex.Message);
        }
    }

    public Task<AgentProjection[]> ReadAgentsAsync()
    {
        return InvokeAsync<AgentProjection[]>(
            LocalRpcMethods.AgentsQuery,
            new LocalRpcAgentQuery());
    }

    public Task<SessionProjection[]> ReadSessionsAsync(bool includeInactive)
    {
        return InvokeAsync<SessionProjection[]>(
            LocalRpcMethods.SessionsQuery,
            new LocalRpcSessionQuery(includeInactive));
    }

    public Task<SessionLocationActivationResult> ActivateLocationAsync(SessionKey key)
    {
        return InvokeAsync<SessionLocationActivationResult>(
            LocalRpcMethods.SessionLocationActivate,
            new LocalRpcSessionLocationActivateRequest(key.AgentId, key.ExternalSessionId));
    }

    private async Task<TResult> InvokeAsync<TResult>(string method, object payload)
    {
        using var timeoutTokenSource = new CancellationTokenSource(timeout);
        var runtime = ReadRuntime();
        var url = RuntimeUrlWithToken(runtime);

        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(url, timeoutTokenSource.Token);
        using var handler = new WebSocketMessageHandler(socket, LocalRpcMessageFormatter.Create(), 1024 * 1024);
        using var rpc = new JsonRpc(handler);
        rpc.StartListening();
        var result = await rpc
            .InvokeWithParameterObjectAsync<TResult>(method, payload, timeoutTokenSource.Token)
            .WaitAsync(timeoutTokenSource.Token);
        if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            await socket.CloseAsync(
                WebSocketCloseStatus.NormalClosure,
                "Request completed",
                timeoutTokenSource.Token);
        }

        return result;
    }

    private LocalRpcRuntimeInfo ReadRuntime()
    {
        var runtime = LocalRpcRuntimeFile.Read(runtimeFilePath);
        if (runtime is null)
        {
            throw new InvalidOperationException(
                $"Squads monitor is not running; runtime file was not found at {ResolvedRuntimeFilePath()}.");
        }

        if (runtime.ProtocolVersion != LocalRpcRuntimeInfo.CurrentProtocolVersion)
        {
            throw new InvalidOperationException(
                $"Unsupported Squads local RPC protocol version: {runtime.ProtocolVersion}.");
        }

        if (!LocalRpcRuntimeFile.IsProcessAlive(runtime))
        {
            throw new InvalidOperationException(
                $"Squads monitor process is not running: {runtime.Pid}.");
        }

        return runtime;
    }

    private string ResolvedRuntimeFilePath()
    {
        return string.IsNullOrWhiteSpace(runtimeFilePath)
            ? LocalRpcRuntimeFile.DefaultPath
            : runtimeFilePath;
    }

    private static Uri RuntimeUrlWithToken(LocalRpcRuntimeInfo runtime)
    {
        var separator = runtime.Url.Contains('?') ? '&' : '?';
        return new Uri($"{runtime.Url}{separator}token={Uri.EscapeDataString(runtime.AuthToken)}");
    }
}
