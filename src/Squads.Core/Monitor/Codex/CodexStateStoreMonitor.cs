using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Codex;

internal sealed class CodexStateStoreMonitor(
    CodexStateStoreOptions options,
    SessionVisibilityOptions visibilityOptions,
    ICodexThreadStateSource threadSource,
    CodexDesktopLocationResolver locationResolver,
    SessionStore sessions,
    ILogger<CodexStateStoreMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.PollInterval);

        await RefreshAsync(stoppingToken);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RefreshAsync(stoppingToken);
        }
    }

    private Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.CompletedTask;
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
            sessions.Apply(new AgentSessionEvent(
                Key: new SessionKey(AgentIds.Codex, thread.ThreadId),
                AgentId: AgentIds.Codex,
                ExternalSessionId: thread.ThreadId,
                Provider: AgentIds.Codex,
                Kind: AgentSessionEventKind.Snapshot,
                Source: new AgentSessionEventSource("codex.state-store", thread.TranscriptPath),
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

        return Task.CompletedTask;
    }
}
