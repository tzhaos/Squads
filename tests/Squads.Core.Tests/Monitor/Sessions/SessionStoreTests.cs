using Squads.Core.Contracts;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Tests.Monitor.Sessions;

public sealed class SessionStoreTests
{
    [Fact]
    public void ApplyRollout_DoesNotOverwriteNewerHookState()
    {
        var store = CreateStore();
        var newerHookAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var olderRolloutAt = newerHookAt.AddMinutes(-5);

        store.ApplyHook(new HookEnvelope(
            Provider: "codex",
            EventType: "PermissionRequest",
            ExternalSessionId: "session-1",
            Cwd: "D:\\Workspace\\Squads",
            ToolName: "shell_command",
            Source: "hook",
            Location: null,
            CandidateLocations: [],
            ReceivedAt: newerHookAt));

        store.ApplyRollout(new CodexRolloutSnapshot(
            ExternalSessionId: "session-1",
            Cwd: "D:\\Workspace\\Squads",
            Title: "Older title",
            Preview: "Older preview",
            CurrentAction: "Waiting for input",
            CurrentToolName: null,
            CurrentActionUpdatedAt: olderRolloutAt,
            LastEvent: "task_complete",
            LastToolName: null,
            Phase: SessionPhase.WaitingForInput,
            SourcePath: "rollout-session-1.jsonl",
            Location: null,
            CandidateLocations: [],
            CreatedAt: olderRolloutAt.AddMinutes(-10),
            LastActivity: olderRolloutAt));

        var session = Assert.Single(store.AllSnapshot());
        Assert.Equal(SessionPhase.WaitingForApproval, session.Phase);
        Assert.Equal("Waiting for approval: shell_command", session.CurrentAction);
        Assert.Equal("shell_command", session.CurrentToolName);
        Assert.Equal(newerHookAt, session.CurrentActionUpdatedAt);
        Assert.Equal(newerHookAt, session.LastActivity);
    }

    [Fact]
    public void ApplyRollout_UpdatesStateWhenItIsNewerThanHook()
    {
        var store = CreateStore();
        var olderHookAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var newerRolloutAt = olderHookAt.AddMinutes(5);

        store.ApplyHook(new HookEnvelope(
            Provider: "codex",
            EventType: "PreToolUse",
            ExternalSessionId: "session-1",
            Cwd: "D:\\Workspace\\Squads",
            ToolName: "shell_command",
            Source: "hook",
            Location: null,
            CandidateLocations: [],
            ReceivedAt: olderHookAt));

        store.ApplyRollout(new CodexRolloutSnapshot(
            ExternalSessionId: "session-1",
            Cwd: "D:\\Workspace\\Squads",
            Title: "Current title",
            Preview: "Current preview",
            CurrentAction: "Waiting for input",
            CurrentToolName: null,
            CurrentActionUpdatedAt: newerRolloutAt,
            LastEvent: "task_complete",
            LastToolName: null,
            Phase: SessionPhase.WaitingForInput,
            SourcePath: "rollout-session-1.jsonl",
            Location: null,
            CandidateLocations: [],
            CreatedAt: olderHookAt.AddMinutes(-10),
            LastActivity: newerRolloutAt));

        var session = Assert.Single(store.AllSnapshot());
        Assert.Equal(SessionPhase.WaitingForInput, session.Phase);
        Assert.Equal("Waiting for input", session.CurrentAction);
        Assert.Equal(newerRolloutAt, session.CurrentActionUpdatedAt);
        Assert.Equal(newerRolloutAt, session.LastActivity);
    }

    [Fact]
    public void ApplyRollout_WithoutActionTimestampDoesNotOverwriteHookState()
    {
        var store = CreateStore();
        var hookAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var metadataWriteAt = hookAt.AddMinutes(5);

        store.ApplyHook(new HookEnvelope(
            Provider: "codex",
            EventType: "PreToolUse",
            ExternalSessionId: "session-1",
            Cwd: "D:\\Workspace\\Squads",
            ToolName: "shell_command",
            Source: "hook",
            Location: null,
            CandidateLocations: [],
            ReceivedAt: hookAt));

        store.ApplyRollout(new CodexRolloutSnapshot(
            ExternalSessionId: "session-1",
            Cwd: "D:\\Workspace\\Squads",
            Title: "Metadata title",
            Preview: null,
            CurrentAction: null,
            CurrentToolName: null,
            CurrentActionUpdatedAt: null,
            LastEvent: "session_meta",
            LastToolName: null,
            Phase: SessionPhase.Idle,
            SourcePath: "rollout-session-1.jsonl",
            Location: null,
            CandidateLocations: [],
            CreatedAt: hookAt.AddMinutes(-10),
            LastActivity: metadataWriteAt));

        var session = Assert.Single(store.AllSnapshot());
        Assert.Equal(SessionPhase.Processing, session.Phase);
        Assert.Equal("Running shell_command", session.CurrentAction);
        Assert.Equal("Metadata title", session.Title);
        Assert.Equal(metadataWriteAt, session.LastActivity);
    }

    [Fact]
    public void ActiveSnapshot_KeepsOldProcessingSessionsVisible()
    {
        var store = CreateStore();
        var oldActivity = DateTimeOffset.UtcNow.AddHours(-2);

        store.ApplyRollout(new CodexRolloutSnapshot(
            ExternalSessionId: "processing-session",
            Cwd: null,
            Title: null,
            Preview: null,
            CurrentAction: "Running shell_command",
            CurrentToolName: "shell_command",
            CurrentActionUpdatedAt: oldActivity,
            LastEvent: "function_call",
            LastToolName: "shell_command",
            Phase: SessionPhase.Processing,
            SourcePath: "rollout-processing-session.jsonl",
            Location: null,
            CandidateLocations: [],
            CreatedAt: oldActivity.AddMinutes(-1),
            LastActivity: oldActivity));

        var session = Assert.Single(store.ActiveSnapshot());
        Assert.Equal(AgentIds.Codex, session.AgentId);
        Assert.Equal("processing-session", session.ExternalSessionId);
        Assert.Equal(new SessionKey(AgentIds.Codex, "processing-session"), session.Key);
    }

    [Fact]
    public void ActiveSnapshot_HidesOldWaitingForInputSessions()
    {
        var store = CreateStore();
        var oldActivity = DateTimeOffset.UtcNow.AddHours(-2);

        store.ApplyRollout(new CodexRolloutSnapshot(
            ExternalSessionId: "idle-session",
            Cwd: null,
            Title: null,
            Preview: null,
            CurrentAction: "Completed",
            CurrentToolName: null,
            CurrentActionUpdatedAt: oldActivity,
            LastEvent: "task_complete",
            LastToolName: null,
            Phase: SessionPhase.WaitingForInput,
            SourcePath: "rollout-idle-session.jsonl",
            Location: null,
            CandidateLocations: [],
            CreatedAt: oldActivity.AddMinutes(-1),
            LastActivity: oldActivity));

        Assert.Empty(store.ActiveSnapshot());
    }

    [Fact]
    public void ActiveSnapshot_HidesStaleProcessingSessions()
    {
        var store = CreateStore();
        var oldActivity = DateTimeOffset.UtcNow.AddHours(-13);

        store.ApplyRollout(new CodexRolloutSnapshot(
            ExternalSessionId: "stale-processing-session",
            Cwd: null,
            Title: null,
            Preview: null,
            CurrentAction: "Running shell_command",
            CurrentToolName: "shell_command",
            CurrentActionUpdatedAt: oldActivity,
            LastEvent: "function_call",
            LastToolName: "shell_command",
            Phase: SessionPhase.Processing,
            SourcePath: "rollout-stale-processing-session.jsonl",
            Location: null,
            CandidateLocations: [],
            CreatedAt: oldActivity.AddMinutes(-1),
            LastActivity: oldActivity));

        Assert.Empty(store.ActiveSnapshot());
    }

    private static SessionStore CreateStore()
    {
        return new SessionStore(new CodexSessionsOptions(
            Root: Path.GetTempPath(),
            ActivePhaseWindow: TimeSpan.FromHours(12),
            VisibleIdleWindow: TimeSpan.FromMinutes(30)));
    }
}
