using System.IO.Pipes;
using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;
using Squads.Core.Locations;
using Squads.Core.Monitor.Configuration;

namespace Squads.Core.Pipes;

public sealed class PipeLocationClient(string pipeName, TimeSpan timeout)
{
    public async Task<SessionLocationActivationResult> ActivateAsync(SessionKey key)
    {
        using var timeoutTokenSource = new CancellationTokenSource(timeout);
        await using var pipe = new NamedPipeClientStream(
            serverName: ".",
            pipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous);

        await pipe.ConnectAsync(timeoutTokenSource.Token);

        using var reader = new StreamReader(pipe, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, leaveOpen: true)
        {
            AutoFlush = true
        };

        var envelope = PipeEnvelope.Create(
            PipeMessageTypes.SessionLocationActivate,
            new SessionLocationActivateRequest(key.AgentId, key.ExternalSessionId));
        await writer.WriteLineAsync(JsonSerializer.Serialize(envelope, JsonDefaults.Web));
        var response = await reader.ReadLineAsync(timeoutTokenSource.Token);
        return string.IsNullOrWhiteSpace(response)
            ? new SessionLocationActivationResult(false, "No pipe response.")
            : JsonSerializer.Deserialize<SessionLocationActivationResult>(response, JsonDefaults.Web)
                ?? new SessionLocationActivationResult(false, "Invalid pipe response.");
    }

    public static PipeLocationClient CreateDefault(TimeSpan timeout)
    {
        return new PipeLocationClient(MonitorDefaults.HookPipeName, timeout);
    }

    private sealed record SessionLocationActivateRequest(
        string AgentId,
        string ExternalSessionId);
}
