using System.Collections.Concurrent;
using Squads.Core.Agents;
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
        var storageKey = ResolveStorageKey(sessionEvent);
        sessions.AddOrUpdate(
            storageKey,
            _ => reducer.Reduce(null, sessionEvent),
            (_, existing) => reducer.Reduce(existing, sessionEvent));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private SessionKey ResolveStorageKey(AgentSessionEvent sessionEvent)
    {
        if (sessionEvent.AgentId != AgentIds.Claude || string.IsNullOrWhiteSpace(sessionEvent.Cwd))
        {
            return sessionEvent.Key;
        }

        if (!IsHookFallback(sessionEvent.Key))
        {
            RemoveClaudeHookFallbacks(sessionEvent.Cwd);
            return sessionEvent.Key;
        }

        return sessions.Values
            .Where(session => session.AgentId == AgentIds.Claude
                && !IsHookFallback(session.Key)
                && SameCwd(session.Cwd, sessionEvent.Cwd))
            .OrderByDescending(session => session.LastActivity)
            .Select(session => session.Key)
            .FirstOrDefault() ?? sessionEvent.Key;
    }

    private void RemoveClaudeHookFallbacks(string cwd)
    {
        var fallbackKeys = sessions.Values
            .Where(session => session.AgentId == AgentIds.Claude
                && IsHookFallback(session.Key)
                && SameCwd(session.Cwd, cwd))
            .Select(session => session.Key)
            .ToArray();

        foreach (var key in fallbackKeys)
        {
            sessions.TryRemove(key, out _);
        }
    }

    private bool IsVisible(SessionState session)
    {
        if (session.Phase is SessionPhase.WaitingForApproval)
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
            SessionPhase.Idle => 3,
            SessionPhase.Ended => 4,
            SessionPhase.WaitingForInput => 5,
            _ => 9
        };
    }

    private static bool IsHookFallback(SessionKey key)
    {
        return key.ExternalSessionId.StartsWith("hook:", StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameCwd(string? left, string? right)
    {
        return !string.IsNullOrWhiteSpace(left)
            && !string.IsNullOrWhiteSpace(right)
            && string.Equals(NormalizeCwd(left), NormalizeCwd(right), StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeCwd(string path)
    {
        return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}
