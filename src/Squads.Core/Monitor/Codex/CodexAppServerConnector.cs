using System.Text.Json;
using Microsoft.Extensions.Logging;
using Squads.Core.Agents;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Monitor.Codex;

internal sealed class CodexAppServerConnector(
    CodexAppServerOptions options,
    CodexAppServerMapper mapper,
    IAgentEventSink sink,
    ILogger<CodexAppServerClient> clientLogger,
    ILogger<CodexAppServerConnector> logger) : IAgentConnector
{
    private CancellationTokenSource? stopTokenSource;
    private CodexAppServerClient? client;
    private Task? loop;

    public string ConnectorId => "codex.app-server";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        stopTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        loop = Task.Run(() => RunAsync(stopTokenSource.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (stopTokenSource is not null)
        {
            await stopTokenSource.CancelAsync();
        }

        if (loop is not null)
        {
            await loop.WaitAsync(cancellationToken);
        }

        if (client is not null)
        {
            await client.DisposeAsync();
        }

        stopTokenSource?.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            client = new CodexAppServerClient(options, clientLogger);
            client.NotificationReceived += HandleNotificationAsync;
            if (!await client.StartAsync(cancellationToken))
            {
                return;
            }

            await RefreshThreadListAsync(cancellationToken);
            using var timer = new PeriodicTimer(options.ThreadListRefreshInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await RefreshThreadListAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Codex app-server connector stopped unexpectedly");
        }
    }

    private async Task RefreshThreadListAsync(CancellationToken cancellationToken)
    {
        if (client is null)
        {
            return;
        }

        var result = await client.ThreadListAsync(cancellationToken);
        var threads = CodexAppServerProtocol.ParseThreadList(result);
        foreach (var thread in threads)
        {
            sink.Publish(mapper.ToSessionEvent(thread, "thread/list"));
        }

        if (threads.Count > 0)
        {
            logger.LogDebug("Imported {Count} Codex app-server threads", threads.Count);
        }
    }

    private async Task HandleNotificationAsync(string method, JsonElement parameters)
    {
        switch (method)
        {
            case "thread/status/changed":
                await HandleThreadStatusChangedAsync(parameters);
                break;
            case "thread/started":
                if (JsonElementReader.FindObject(parameters, "thread") is { } startedThread)
                {
                    PublishThread(startedThread, method);
                }
                break;
            case "thread/name/updated":
                await RefreshThreadByIdAsync(JsonElementReader.FindString(parameters, "threadId"), method);
                break;
            case "thread/archived":
                PublishArchived(JsonElementReader.FindString(parameters, "threadId"));
                break;
        }
    }

    private async Task HandleThreadStatusChangedAsync(JsonElement parameters)
    {
        var threadId = JsonElementReader.FindString(parameters, "threadId");
        if (string.IsNullOrWhiteSpace(threadId))
        {
            return;
        }

        await RefreshThreadByIdAsync(threadId, "thread/status/changed");
    }

    private async Task RefreshThreadByIdAsync(string? threadId, string eventName)
    {
        if (client is null || string.IsNullOrWhiteSpace(threadId))
        {
            return;
        }

        var result = await client.ThreadReadAsync(threadId, CancellationToken.None);
        if (JsonElementReader.FindObject(result, "thread") is { } thread)
        {
            PublishThread(thread, eventName);
        }
    }

    private void PublishThread(JsonElement threadElement, string eventName)
    {
        var thread = CodexAppServerProtocol.ParseThread(threadElement);
        if (thread is not null)
        {
            sink.Publish(mapper.ToSessionEvent(thread, eventName));
        }
    }

    private void PublishArchived(string? threadId)
    {
        if (string.IsNullOrWhiteSpace(threadId))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        sink.Publish(new AgentSessionEvent(
            Key: new SessionKey(AgentIds.Codex, threadId),
            AgentId: AgentIds.Codex,
            ExternalSessionId: threadId,
            Provider: AgentIds.Codex,
            Kind: AgentSessionEventKind.Snapshot,
            Source: new AgentSessionEventSource(ConnectorId, null),
            Phase: SessionPhase.Ended,
            Cwd: null,
            Title: null,
            Preview: null,
            CurrentAction: "Codex thread archived",
            CurrentToolName: null,
            CurrentActionUpdatedAt: now,
            LastEvent: "thread/archived",
            LastToolName: null,
            SourcePath: null,
            Location: null,
            CandidateLocations: [],
            LocationHint: null,
            CreatedAt: null,
            ObservedAt: now));
    }
}
