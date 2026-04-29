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
            sessions.ApplyCodexThread(
                thread,
                index == 0 ? SessionPhase.Processing : SessionPhase.Idle,
                locations.FirstOrDefault(),
                locations);
        }

        if (threads.Count > 0)
        {
            logger.LogDebug("Imported {Count} Codex state store threads", threads.Count);
        }

        return Task.CompletedTask;
    }
}
