using System.Collections.Concurrent;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Codex;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Transcripts;

namespace Squads.Core.Monitor.Sessions;

internal sealed class SessionStore(SessionVisibilityOptions options)
{
    private readonly ConcurrentDictionary<SessionKey, SessionState> sessions = new();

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

    public void ApplyHook(HookEnvelope hook)
    {
        var externalSessionId = string.IsNullOrWhiteSpace(hook.ExternalSessionId)
            ? $"hook:{hook.Cwd ?? "unknown"}"
            : hook.ExternalSessionId;
        var agentId = string.IsNullOrWhiteSpace(hook.Provider)
            ? AgentIds.Codex
            : hook.Provider;

        Upsert(new SessionState(
            Key: new SessionKey(agentId, externalSessionId),
            AgentId: agentId,
            ExternalSessionId: externalSessionId,
            Provider: hook.Provider,
            Phase: SessionPhaseResolver.FromHook(hook.EventType),
            Cwd: hook.Cwd,
            Title: hook.Title ?? HookTitle(hook, agentId),
            Preview: hook.ToolName ?? hook.EventType,
            CurrentAction: HookActionText(hook),
            CurrentToolName: hook.ToolName,
            CurrentActionUpdatedAt: hook.ReceivedAt,
            LastEvent: hook.EventType,
            LastToolName: hook.ToolName,
            SourcePath: hook.SourcePath,
            Location: hook.Location,
            CandidateLocations: hook.CandidateLocations,
            CreatedAt: hook.ReceivedAt,
            LastActivity: hook.ReceivedAt));
    }

    public void ApplyCodexThread(
        CodexThreadState thread,
        SessionPhase phase,
        SessionLocation? location,
        IReadOnlyList<SessionLocation> candidateLocations)
    {
        Upsert(new SessionState(
            Key: new SessionKey(AgentIds.Codex, thread.ThreadId),
            AgentId: AgentIds.Codex,
            ExternalSessionId: thread.ThreadId,
            Provider: AgentIds.Codex,
            Phase: phase,
            Cwd: thread.WorkingDirectory,
            Title: thread.Title,
            Preview: thread.Source,
            CurrentAction: "Codex Desktop active",
            CurrentToolName: null,
            CurrentActionUpdatedAt: thread.UpdatedAt,
            LastEvent: "codex.state",
            LastToolName: null,
            SourcePath: thread.TranscriptPath,
            Location: location,
            CandidateLocations: candidateLocations,
            CreatedAt: thread.CreatedAt,
            LastActivity: thread.UpdatedAt));
    }

    public void ApplyTranscript(SessionTranscriptObservation observation)
    {
        sessions.AddOrUpdate(
            observation.Key,
            _ => CreateTranscriptOnlySession(observation),
            (_, existing) =>
            {
                if (observation.ObservedAt < existing.LastActivity)
                {
                    return existing;
                }

                return existing with
                {
                    Title = existing.Title ?? observation.Title,
                    Preview = observation.Preview ?? existing.Preview,
                    SourcePath = observation.Path,
                    LastEvent = "transcript.updated",
                    LastActivity = observation.ObservedAt
                };
            });
    }

    private void Upsert(SessionState incoming)
    {
        sessions.AddOrUpdate(
            incoming.Key,
            incoming,
            (_, existing) =>
            {
                var stateIsCurrent = IsStateAtLeastAsNew(incoming, existing);
                var contentIsCurrent = incoming.LastActivity >= existing.LastActivity;

                return existing with
                {
                    Phase = stateIsCurrent ? incoming.Phase : existing.Phase,
                    Cwd = contentIsCurrent ? incoming.Cwd ?? existing.Cwd : existing.Cwd ?? incoming.Cwd,
                    Title = contentIsCurrent ? incoming.Title ?? existing.Title : existing.Title ?? incoming.Title,
                    Preview = contentIsCurrent ? incoming.Preview ?? existing.Preview : existing.Preview,
                    CurrentAction = stateIsCurrent ? incoming.CurrentAction ?? existing.CurrentAction : existing.CurrentAction,
                    CurrentToolName = stateIsCurrent ? incoming.CurrentToolName ?? existing.CurrentToolName : existing.CurrentToolName,
                    CurrentActionUpdatedAt = stateIsCurrent
                        ? incoming.CurrentActionUpdatedAt ?? existing.CurrentActionUpdatedAt
                        : existing.CurrentActionUpdatedAt,
                    LastEvent = stateIsCurrent ? incoming.LastEvent ?? existing.LastEvent : existing.LastEvent,
                    LastToolName = stateIsCurrent ? incoming.LastToolName ?? existing.LastToolName : existing.LastToolName,
                    SourcePath = contentIsCurrent ? incoming.SourcePath ?? existing.SourcePath : existing.SourcePath ?? incoming.SourcePath,
                    Location = stateIsCurrent ? incoming.Location ?? existing.Location : existing.Location,
                    CandidateLocations = stateIsCurrent && incoming.CandidateLocations.Count > 0
                        ? incoming.CandidateLocations
                        : existing.CandidateLocations,
                    LastActivity = incoming.LastActivity > existing.LastActivity ? incoming.LastActivity : existing.LastActivity
                };
            });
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

    private static string? HookActionText(HookEnvelope hook)
    {
        return hook.EventType switch
        {
            "PermissionRequest" => $"Waiting for approval: {hook.ToolName ?? "tool"}",
            "PreToolUse" => $"Running {hook.ToolName ?? "tool"}",
            "PostToolUse" => $"Finished {hook.ToolName ?? "tool"}",
            "UserPromptSubmit" => "Thinking",
            "Stop" => "Waiting for input",
            "SessionStart" => "Starting",
            _ => hook.ToolName ?? hook.EventType
        };
    }

    private static string? HookTitle(HookEnvelope hook, string agentId)
    {
        if (string.IsNullOrWhiteSpace(hook.Cwd))
        {
            return agentId;
        }

        var projectName = Path.GetFileName(hook.Cwd.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return string.IsNullOrWhiteSpace(projectName)
            ? agentId
            : $"{agentId}: {projectName}";
    }

    private static SessionState CreateTranscriptOnlySession(SessionTranscriptObservation observation)
    {
        return new SessionState(
            Key: observation.Key,
            AgentId: observation.Key.AgentId,
            ExternalSessionId: observation.Key.ExternalSessionId,
            Provider: observation.Key.AgentId,
            Phase: SessionPhase.Idle,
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
            CreatedAt: observation.ObservedAt,
            LastActivity: observation.ObservedAt);
    }
}
