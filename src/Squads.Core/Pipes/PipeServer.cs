using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Squads.Core.Contracts.Json;
using Squads.Core.Contracts;
using Squads.Core.Locations;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Pipes;

internal sealed class PipeServer(
    ILogger<PipeServer> logger,
    HookIngestionService hooks,
    SessionStore sessions,
    ISessionLocationActivator locationActivator) : BackgroundService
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
                logger.LogWarning(ex, "Pipe server failed while handling a connection");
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
            var envelope = JsonSerializer.Deserialize<PipeEnvelope>(line, JsonDefaults.Web);
            if (envelope is null || envelope.ProtocolVersion != PipeEnvelope.CurrentProtocolVersion)
            {
                await writer.WriteLineAsync("unsupported pipe protocol");
                return;
            }

            await RouteAsync(envelope, writer);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Pipe server received invalid JSON");
            await writer.WriteLineAsync("invalid json");
        }
    }

    private async Task RouteAsync(PipeEnvelope envelope, StreamWriter writer)
    {
        switch (envelope.MessageType)
        {
            case PipeMessageTypes.AgentEvent:
                hooks.ApplyHookDeliveryPayload(envelope.Payload.Clone());
                await writer.WriteLineAsync("ok");
                break;
            case PipeMessageTypes.SessionsQuery:
                await WriteSessionsAsync(envelope.Payload, writer);
                break;
            case PipeMessageTypes.SessionLocationActivate:
                await ActivateSessionLocationAsync(envelope.Payload, writer);
                break;
            default:
                await writer.WriteLineAsync($"unsupported message type: {envelope.MessageType}");
                break;
        }
    }

    private async Task WriteSessionsAsync(JsonElement payload, StreamWriter writer)
    {
        var query = payload.Deserialize<SessionQuery>(JsonDefaults.Web) ?? new SessionQuery(IncludeInactive: false);
        var snapshot = query.IncludeInactive
            ? sessions.AllSnapshot()
            : sessions.ActiveSnapshot();
        await writer.WriteLineAsync(JsonSerializer.Serialize(snapshot, JsonDefaults.Web));
    }

    private async Task ActivateSessionLocationAsync(JsonElement payload, StreamWriter writer)
    {
        var request = payload.Deserialize<SessionLocationActivateRequest>(JsonDefaults.Web);
        if (request is null
            || string.IsNullOrWhiteSpace(request.AgentId)
            || string.IsNullOrWhiteSpace(request.ExternalSessionId))
        {
            await WriteActivationResultAsync(
                writer,
                new SessionLocationActivationResult(false, "Invalid session location activation request."));
            return;
        }

        var key = new SessionKey(request.AgentId, request.ExternalSessionId);
        var session = sessions.Find(key);
        if (session is null)
        {
            await WriteActivationResultAsync(
                writer,
                new SessionLocationActivationResult(
                    false,
                    $"Session not found: {request.AgentId}/{request.ExternalSessionId}."));
            return;
        }

        if (session.Location is null)
        {
            await WriteActivationResultAsync(
                writer,
                new SessionLocationActivationResult(false, "Session has no known location."));
            return;
        }

        if (!locationActivator.CanActivate(session.Location))
        {
            await WriteActivationResultAsync(
                writer,
                new SessionLocationActivationResult(
                    false,
                    "Session location has no window handle or process id to activate."));
            return;
        }

        var result = await locationActivator.ActivateAsync(session.Location, CancellationToken.None);
        await WriteActivationResultAsync(writer, result);
    }

    private static Task WriteActivationResultAsync(
        StreamWriter writer,
        SessionLocationActivationResult result)
    {
        return writer.WriteLineAsync(JsonSerializer.Serialize(result, JsonDefaults.Web));
    }

    private sealed record SessionQuery(bool IncludeInactive);

    private sealed record SessionLocationActivateRequest(
        string AgentId,
        string ExternalSessionId);
}
