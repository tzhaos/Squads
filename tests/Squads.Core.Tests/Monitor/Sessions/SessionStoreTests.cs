using Squads.Core.Contracts;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Tests.Monitor.Sessions;

public sealed class SessionStoreTests
{
    [Fact]
    public void ApplyHook_UsesAgentAwareSessionKey()
    {
        var store = CreateStore();
        var receivedAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "PreToolUse",
            externalSessionId: "session-1",
            toolName: "shell_command",
            receivedAt: receivedAt));

        var session = Assert.Single(store.AllSnapshot());
        Assert.Equal(AgentIds.Codex, session.AgentId);
        Assert.Equal("session-1", session.ExternalSessionId);
        Assert.Equal(new SessionKey(AgentIds.Codex, "session-1"), session.Key);
        Assert.Equal(SessionPhase.Processing, session.Phase);
        Assert.Equal("Running shell_command", session.CurrentAction);
        Assert.Equal(receivedAt, session.CurrentActionUpdatedAt);
    }

    [Fact]
    public void ApplyHook_DoesNotOverwriteNewerStateWithOlderHook()
    {
        var store = CreateStore();
        var newerAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var olderAt = newerAt.AddMinutes(-5);

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "PermissionRequest",
            externalSessionId: "session-1",
            toolName: "shell_command",
            receivedAt: newerAt));

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "Stop",
            externalSessionId: "session-1",
            toolName: null,
            receivedAt: olderAt));

        var session = Assert.Single(store.AllSnapshot());
        Assert.Equal(SessionPhase.WaitingForApproval, session.Phase);
        Assert.Equal("Waiting for approval: shell_command", session.CurrentAction);
        Assert.Equal("shell_command", session.CurrentToolName);
        Assert.Equal(newerAt, session.CurrentActionUpdatedAt);
        Assert.Equal(newerAt, session.LastActivity);
    }

    [Fact]
    public void ApplyHook_UpdatesStateWhenIncomingHookIsNewer()
    {
        var store = CreateStore();
        var olderAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var newerAt = olderAt.AddMinutes(5);

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "PreToolUse",
            externalSessionId: "session-1",
            toolName: "shell_command",
            receivedAt: olderAt));

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "Stop",
            externalSessionId: "session-1",
            toolName: null,
            receivedAt: newerAt));

        var session = Assert.Single(store.AllSnapshot());
        Assert.Equal(SessionPhase.WaitingForInput, session.Phase);
        Assert.Equal("Waiting for input", session.CurrentAction);
        Assert.Equal(newerAt, session.CurrentActionUpdatedAt);
        Assert.Equal(newerAt, session.LastActivity);
    }

    [Fact]
    public void ApplyHook_PreservesNewerLocationWhenOlderHookArrives()
    {
        var store = CreateStore();
        var newerAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var olderAt = newerAt.AddMinutes(-5);
        var newerLocation = CreateLocation(processId: 40, windowHandle: 123, observedAt: newerAt);
        var olderLocation = CreateLocation(processId: 20, windowHandle: 456, observedAt: olderAt);

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "PreToolUse",
            externalSessionId: "session-1",
            toolName: "shell_command",
            location: newerLocation,
            candidateLocations: [newerLocation],
            receivedAt: newerAt));

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "Stop",
            externalSessionId: "session-1",
            toolName: null,
            location: olderLocation,
            candidateLocations: [olderLocation],
            receivedAt: olderAt));

        var session = Assert.Single(store.AllSnapshot());
        Assert.Equal(40, session.Location?.ProcessId);
        Assert.Equal((nint)123, session.Location?.WindowHandle);
        Assert.Single(session.CandidateLocations);
        Assert.Equal((nint)123, session.CandidateLocations[0].WindowHandle);
    }

    [Fact]
    public void ActiveSnapshot_KeepsRecentProcessingSessionsVisible()
    {
        var store = CreateStore();
        var recentActivity = DateTimeOffset.UtcNow.AddMinutes(-5);

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "PreToolUse",
            externalSessionId: "processing-session",
            toolName: "shell_command",
            receivedAt: recentActivity));

        var session = Assert.Single(store.ActiveSnapshot());
        Assert.Equal("processing-session", session.ExternalSessionId);
    }

    [Fact]
    public void ActiveSnapshot_HidesOldWaitingForInputSessions()
    {
        var store = CreateStore();
        var oldActivity = DateTimeOffset.UtcNow.AddHours(-2);

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "Stop",
            externalSessionId: "idle-session",
            toolName: null,
            receivedAt: oldActivity));

        Assert.Empty(store.ActiveSnapshot());
    }

    [Fact]
    public void ActiveSnapshot_HidesStaleProcessingSessions()
    {
        var store = CreateStore();
        var oldActivity = DateTimeOffset.UtcNow.AddHours(-13);

        store.ApplyHook(CreateHook(
            provider: AgentIds.Codex,
            eventType: "PreToolUse",
            externalSessionId: "stale-processing-session",
            toolName: "shell_command",
            receivedAt: oldActivity));

        Assert.Empty(store.ActiveSnapshot());
    }

    private static HookEnvelope CreateHook(
        string provider,
        string eventType,
        string externalSessionId,
        string? toolName,
        DateTimeOffset receivedAt,
        SessionLocation? location = null,
        IReadOnlyList<SessionLocation>? candidateLocations = null)
    {
        return new HookEnvelope(
            Provider: provider,
            EventType: eventType,
            ExternalSessionId: externalSessionId,
            Cwd: "D:\\Workspace\\Squads",
            ToolName: toolName,
            Source: "hook",
            Location: location,
            CandidateLocations: candidateLocations ?? [],
            ReceivedAt: receivedAt);
    }

    private static SessionLocation CreateLocation(int processId, nint windowHandle, DateTimeOffset observedAt)
    {
        return new SessionLocation(
            Kind: SessionLocationKind.WindowsTerminal,
            ProcessId: processId,
            WindowHandle: windowHandle,
            ProcessName: "WindowsTerminal",
            ExecutablePath: "C:\\Program Files\\WindowsApps\\WindowsTerminal.exe",
            WindowTitle: "Squads",
            WorkingDirectory: "D:\\Workspace\\Squads",
            AppUserModelId: null,
            TerminalProfile: null,
            TerminalSessionId: null,
            Confidence: SessionLocationConfidence.High,
            Reason: "test",
            ObservedAt: observedAt);
    }

    private static SessionStore CreateStore()
    {
        return new SessionStore(new SessionVisibilityOptions(
            ActivePhaseWindow: TimeSpan.FromHours(12),
            VisibleIdleWindow: TimeSpan.FromMinutes(30)));
    }
}
