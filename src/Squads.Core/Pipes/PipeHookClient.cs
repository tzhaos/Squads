using System.IO.Pipes;
using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Pipes;

internal sealed class PipeHookClient(string pipeName, TimeSpan timeout)
{
    public async Task<PipeDeliveryResult> DeliverAsync(HookDeliveryEnvelope envelope)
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

        var pipeEnvelope = PipeEnvelope.Create(PipeMessageTypes.AgentEvent, envelope);
        await writer.WriteLineAsync(JsonSerializer.Serialize(pipeEnvelope, JsonDefaults.Web));
        var response = await reader.ReadLineAsync(timeoutTokenSource.Token);
        return response == "ok"
            ? new PipeDeliveryResult(IsSuccess: true)
            : new PipeDeliveryResult(IsSuccess: false, Error: response ?? "No pipe response.");
    }
}
