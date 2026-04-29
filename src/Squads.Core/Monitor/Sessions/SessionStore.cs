using System.Collections.Concurrent;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Transcripts;

namespace Squads.Core.Monitor.Sessions;

internal sealed class SessionStore(
    SessionVisibilityOptions options,
    SessionReducer reducer)
{
    private readonly ConcurrentDictionary<SessionKey, SessionState> sessions = new();

    public event EventHandler? Changed;

    public SessionState[] Snapshot()
    {
        return ActiveSnapshot();
    }

    public SessionState[] ActiveSnapshot()
    {
        return sessions.Values
            .Where(IsVisible)
            .OrderBy(session => QueuePriority(session))
            .ThenByDescending(session => session.LastActivity)
            .ToArray();
    }

    public SessionState[] AllSnapshot()
    {
        return sessions.Values
            .OrderByDescending(session => session.LastActivity)
            .ToArray();
    }

    public SessionState? Find(SessionKey key)
    {
        return sessions.TryGetValue(key, out var session)
            ? session
            : null;
    }

    public SessionTranscriptSource[] TranscriptSources()
    {
        return sessions.Values
            .Where(session => !string.IsNullOrWhiteSpace(session.SourcePath))
            .Select(session => new SessionTranscriptSource(
                session.Key,
                session.SourcePath!,
                session.LastActivity))
            .DistinctBy(source => $"{source.Key.AgentId}:{source.Key.ExternalSessionId}:{source.Path}")
            .ToArray();
    }

    public void Apply(AgentSessionEvent sessionEvent)
    {
        sessions.AddOrUpdate(
            sessionEvent.Key,
            _ => reducer.Reduce(null, sessionEvent),
            (_, existing) => reducer.Reduce(existing, sessionEvent));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private bool IsVisible(SessionState session)
    {
        if (session.Phase is SessionPhase.WaitingForApproval
            or SessionPhase.WaitingForInput)
        {
            return true;
        }

        return DateTimeOffset.UtcNow - session.LastActivity <= options.VisibleIdleWindow;
    }

    private static int QueuePriority(SessionState session)
    {
        return session.Phase switch
        {
            SessionPhase.WaitingForApproval => 0,
            SessionPhase.Processing => 1,
            SessionPhase.Compacting => 2,
            SessionPhase.WaitingForInput => 3,
            SessionPhase.Idle => 4,
            SessionPhase.Ended => 5,
            _ => 9
        };
    }

}
