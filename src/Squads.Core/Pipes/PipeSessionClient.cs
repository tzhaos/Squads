using System.IO.Pipes;
using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;
using Squads.Core.Monitor.Configuration;

namespace Squads.Core.Pipes;

public sealed class PipeSessionClient(string pipeName, TimeSpan timeout)
{
    public async Task<SessionState[]> ReadAsync(bool includeInactive)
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
            PipeMessageTypes.SessionsQuery,
            new SessionQuery(includeInactive));
        await writer.WriteLineAsync(JsonSerializer.Serialize(envelope, JsonDefaults.Web));
        var response = await reader.ReadLineAsync(timeoutTokenSource.Token);
        return string.IsNullOrWhiteSpace(response)
            ? []
            : JsonSerializer.Deserialize<SessionState[]>(response, JsonDefaults.Web) ?? [];
    }

    public static PipeSessionClient CreateDefault(TimeSpan timeout)
    {
        return new PipeSessionClient(MonitorDefaults.HookPipeName, timeout);
    }

    private sealed record SessionQuery(bool IncludeInactive)
    {
    }
}
