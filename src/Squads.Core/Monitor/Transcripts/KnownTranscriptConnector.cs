using Microsoft.Extensions.Logging;
using Squads.Core.Agents;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Transcripts;

internal sealed class KnownTranscriptConnector(
    SessionVisibilityOptions options,
    SessionStore sessions,
    SessionTranscriptReader reader,
    IAgentEventSink sink,
    ILogger<KnownTranscriptConnector> logger) : IAgentConnector
{
    private CancellationTokenSource? stopTokenSource;
    private Task? loop;

    public string ConnectorId => "known-transcript";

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
        using var timer = new PeriodicTimer(options.TranscriptPollInterval);

        Refresh();
        while (await timer.WaitForNextTickAsync(cancellationToken))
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

            sink.Publish(new AgentSessionEvent(
                Key: observation.Key,
                AgentId: observation.Key.AgentId,
                ExternalSessionId: observation.Key.ExternalSessionId,
                Provider: observation.Key.AgentId,
                Kind: AgentSessionEventKind.Transcript,
                Source: new AgentSessionEventSource(ConnectorId, observation.Path),
                Phase: observation.Phase,
                Cwd: null,
                Title: observation.Title,
                Preview: observation.Preview,
                CurrentAction: observation.CurrentAction,
                CurrentToolName: null,
                CurrentActionUpdatedAt: observation.CurrentActionUpdatedAt,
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
