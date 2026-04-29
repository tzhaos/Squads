using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Claude;

internal sealed class ClaudeSessionMonitor(
    ClaudeSessionMonitorOptions options,
    IClaudeSessionStateSource source,
    ClaudeSessionLocationResolver locationResolver,
    SessionStore sessions,
    ILogger<ClaudeSessionMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.PollInterval);

        Refresh();
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var now = DateTimeOffset.UtcNow;
        var imported = 0;
        foreach (var session in source.ReadSessions())
        {
            if (!IsProcessAlive(session.ProcessId))
            {
                continue;
            }

            var locations = locationResolver.Resolve(session, now);
            sessions.ApplyClaudeSession(session, locations.FirstOrDefault(), locations, now);
            imported++;
        }

        if (imported > 0)
        {
            logger.LogDebug("Imported {Count} Claude sessions", imported);
        }
    }

    private static bool IsProcessAlive(int processId)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
