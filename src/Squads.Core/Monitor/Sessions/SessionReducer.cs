using Squads.Core.Contracts;
using Squads.Core.Locations;

namespace Squads.Core.Monitor.Sessions;

internal sealed class SessionReducer(SessionLocationResolver locationResolver)
{
    public SessionState Reduce(SessionState? existing, AgentSessionEvent incoming)
    {
        var incomingState = CreateState(incoming);
        if (existing is null)
        {
            return incomingState;
        }

        var stateIsCurrent = IsStateAtLeastAsNew(incomingState, existing);
        var contentIsCurrent = incomingState.LastActivity >= existing.LastActivity;
        var titleIsCurrent = contentIsCurrent
            || (incoming.Kind == AgentSessionEventKind.Transcript
                && !string.IsNullOrWhiteSpace(incomingState.Title));

        return existing with
        {
            Phase = stateIsCurrent ? incomingState.Phase : existing.Phase,
            Cwd = contentIsCurrent ? incomingState.Cwd ?? existing.Cwd : existing.Cwd ?? incomingState.Cwd,
            Title = titleIsCurrent ? incomingState.Title ?? existing.Title : existing.Title ?? incomingState.Title,
            Preview = contentIsCurrent ? incomingState.Preview ?? existing.Preview : existing.Preview,
            CurrentAction = stateIsCurrent ? incomingState.CurrentAction ?? existing.CurrentAction : existing.CurrentAction,
            CurrentToolName = stateIsCurrent ? incomingState.CurrentToolName ?? existing.CurrentToolName : existing.CurrentToolName,
            CurrentActionUpdatedAt = stateIsCurrent
                ? incomingState.CurrentActionUpdatedAt ?? existing.CurrentActionUpdatedAt
                : existing.CurrentActionUpdatedAt,
            LastEvent = stateIsCurrent ? incomingState.LastEvent ?? existing.LastEvent : existing.LastEvent,
            LastToolName = stateIsCurrent ? incomingState.LastToolName ?? existing.LastToolName : existing.LastToolName,
            Source = stateIsCurrent ? incomingState.Source : existing.Source,
            SourcePath = contentIsCurrent ? incomingState.SourcePath ?? existing.SourcePath : existing.SourcePath ?? incomingState.SourcePath,
            Location = stateIsCurrent ? incomingState.Location ?? existing.Location : existing.Location,
            CandidateLocations = stateIsCurrent && incomingState.CandidateLocations.Count > 0
                ? incomingState.CandidateLocations
                : existing.CandidateLocations,
            LastActivity = incomingState.LastActivity > existing.LastActivity
                ? incomingState.LastActivity
                : existing.LastActivity
        };
    }

    private SessionState CreateState(AgentSessionEvent incoming)
    {
        var shouldResolveLocationHint = incoming.LocationHint is not null
            && incoming.Location is null
            && incoming.CandidateLocations.Count == 0;
        var locationResolution = shouldResolveLocationHint
            ? locationResolver.Resolve(incoming.LocationHint!)
            : null;
        var candidateLocations = MergeCandidateLocations(
            incoming.CandidateLocations,
            locationResolution?.Candidates ?? []);
        var primaryLocation = incoming.Location
            ?? locationResolution?.Primary
            ?? candidateLocations.FirstOrDefault();

        return new SessionState(
            Key: incoming.Key,
            AgentId: incoming.AgentId,
            ExternalSessionId: incoming.ExternalSessionId,
            Provider: incoming.Provider,
            Phase: incoming.Phase ?? SessionPhase.Idle,
            Cwd: incoming.Cwd,
            Title: incoming.Title,
            Preview: incoming.Preview,
            CurrentAction: incoming.CurrentAction,
            CurrentToolName: incoming.CurrentToolName,
            CurrentActionUpdatedAt: incoming.CurrentActionUpdatedAt,
            LastEvent: incoming.LastEvent,
            LastToolName: incoming.LastToolName,
            Source: incoming.Source,
            SourcePath: incoming.SourcePath ?? incoming.Source.Path,
            Location: primaryLocation,
            CandidateLocations: candidateLocations,
            CreatedAt: incoming.CreatedAt ?? incoming.ObservedAt,
            LastActivity: incoming.ObservedAt);
    }

    private static IReadOnlyList<SessionLocation> MergeCandidateLocations(
        IReadOnlyList<SessionLocation> left,
        IReadOnlyList<SessionLocation> right)
    {
        return left
            .Concat(right)
            .DistinctBy(LocationIdentity)
            .OrderByDescending(location => location.Confidence)
            .ThenBy(location => location.WindowHandle is null)
            .ToArray();
    }

    private static string LocationIdentity(SessionLocation location)
    {
        return location.WindowHandle is { } handle && handle != 0
            ? $"window:{handle}"
            : location.ProcessId is { } processId
                ? $"process:{processId}"
                : $"{location.Kind}:{location.WorkingDirectory}:{location.TerminalSessionId}";
    }

    private static bool IsStateAtLeastAsNew(SessionState incoming, SessionState existing)
    {
        if (incoming.CurrentActionUpdatedAt is not { } incomingTimestamp)
        {
            return false;
        }

        return existing.CurrentActionUpdatedAt is not { } existingTimestamp
            || incomingTimestamp >= existingTimestamp;
    }
}
