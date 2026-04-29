using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Squads.Core.Contracts.Json;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Hooks;

internal sealed class NamedPipeHookServer(
    ILogger<NamedPipeHookServer> logger,
    HookIngestionService hooks,
    SessionStore sessions) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                MonitorDefaults.HookPipeName,
                PipeDirection.InOut,
                maxNumberOfServerInstances: 1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);

            try
            {
                await pipe.WaitForConnectionAsync(stoppingToken);
                await HandleConnectionAsync(pipe, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Named pipe hook server failed while handling a connection");
            }
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(pipe, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, leaveOpen: true)
        {
            AutoFlush = true
        };

        var line = await reader.ReadLineAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(line))
        {
            await writer.WriteLineAsync("empty payload");
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(line);
            if (IsSessionQuery(document.RootElement, out var includeInactive))
            {
                var snapshot = includeInactive
                    ? sessions.AllSnapshot()
                    : sessions.ActiveSnapshot();
                await writer.WriteLineAsync(JsonSerializer.Serialize(snapshot, JsonDefaults.Web));
                return;
            }

            hooks.ApplyHookDeliveryPayload(document.RootElement.Clone());
            await writer.WriteLineAsync("ok");
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Named pipe hook server received invalid JSON");
            await writer.WriteLineAsync("invalid json");
        }
    }

    private static bool IsSessionQuery(JsonElement element, out bool includeInactive)
    {
        includeInactive = false;
        if (!element.TryGetProperty("messageType", out var messageType)
            || messageType.GetString() != "sessions.query")
        {
            return false;
        }

        if (element.TryGetProperty("includeInactive", out var includeInactiveElement)
            && includeInactiveElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            includeInactive = includeInactiveElement.GetBoolean();
        }

        return true;
    }
}
