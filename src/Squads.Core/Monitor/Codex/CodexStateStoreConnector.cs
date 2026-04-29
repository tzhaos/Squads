using Microsoft.Extensions.Logging;
using Squads.Core.Agents;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Configuration;

namespace Squads.Core.Monitor.Codex;

internal sealed class CodexStateStoreConnector(
    CodexStateStoreOptions options,
    SessionVisibilityOptions visibilityOptions,
    ICodexThreadStateSource threadSource,
    CodexDesktopLocationResolver locationResolver,
    IAgentEventSink sink,
    ILogger<CodexStateStoreConnector> logger) : IAgentConnector
{
    private CancellationTokenSource? stopTokenSource;
    private Task? loop;

    public string ConnectorId => "codex.state-store";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        stopTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        loop = Task.Run(() => RunAsync(stopTokenSource.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (stopTokenSource is null || loop is null)
        {
            return;
        }

        await stopTokenSource.CancelAsync();
        await loop.WaitAsync(cancellationToken);
        stopTokenSource.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(options.PollInterval);

        Refresh(cancellationToken);
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            Refresh(cancellationToken);
        }
    }

    private void Refresh(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var threads = threadSource.ReadRecentThreads(
            now,
            visibilityOptions.ActivePhaseWindow,
            options.MaxThreads);

        for (var index = 0; index < threads.Count; index++)
        {
            var thread = threads[index];
            var locations = locationResolver.Resolve(thread, now);
            sink.Publish(new AgentSessionEvent(
                Key: new SessionKey(AgentIds.Codex, thread.ThreadId),
                AgentId: AgentIds.Codex,
                ExternalSessionId: thread.ThreadId,
                Provider: AgentIds.Codex,
                Kind: AgentSessionEventKind.Snapshot,
                Source: new AgentSessionEventSource(ConnectorId, thread.TranscriptPath),
                Phase: index == 0 ? SessionPhase.Processing : SessionPhase.Idle,
                Cwd: thread.WorkingDirectory,
                Title: thread.Title,
                Preview: thread.Source,
                CurrentAction: "Codex Desktop active",
                CurrentToolName: null,
                CurrentActionUpdatedAt: thread.UpdatedAt,
                LastEvent: "codex.state",
                LastToolName: null,
                SourcePath: thread.TranscriptPath,
                Location: locations.FirstOrDefault(),
                CandidateLocations: locations,
                LocationHint: null,
                CreatedAt: thread.CreatedAt,
                ObservedAt: thread.UpdatedAt));
        }

        if (threads.Count > 0)
        {
            logger.LogDebug("Imported {Count} Codex state store threads", threads.Count);
        }
    }
}
