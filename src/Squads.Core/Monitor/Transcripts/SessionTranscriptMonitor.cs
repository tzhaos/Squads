using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Transcripts;

internal sealed class SessionTranscriptMonitor(
    SessionVisibilityOptions options,
    SessionStore sessions,
    SessionTranscriptReader reader,
    ILogger<SessionTranscriptMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.TranscriptPollInterval);

        Refresh();
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var imported = 0;
        foreach (var source in sessions.TranscriptSources())
        {
            var observation = reader.ReadIfChanged(source);
            if (observation is null)
            {
                continue;
            }

            sessions.Apply(new AgentSessionEvent(
                Key: observation.Key,
                AgentId: observation.Key.AgentId,
                ExternalSessionId: observation.Key.ExternalSessionId,
                Provider: observation.Key.AgentId,
                Kind: AgentSessionEventKind.Transcript,
                Source: new AgentSessionEventSource("known-transcript", observation.Path),
                Phase: null,
                Cwd: null,
                Title: observation.Title,
                Preview: observation.Preview,
                CurrentAction: null,
                CurrentToolName: null,
                CurrentActionUpdatedAt: null,
                LastEvent: "transcript.updated",
                LastToolName: null,
                SourcePath: observation.Path,
                Location: null,
                CandidateLocations: [],
                LocationHint: null,
                CreatedAt: null,
                ObservedAt: observation.ObservedAt));
            imported++;
        }

        if (imported > 0)
        {
            logger.LogDebug("Imported {Count} transcript updates", imported);
        }
    }
}
