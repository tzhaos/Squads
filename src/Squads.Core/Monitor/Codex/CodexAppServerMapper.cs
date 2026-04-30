using Squads.Core.Contracts;

namespace Squads.Core.Monitor.Codex;

internal sealed class CodexAppServerMapper(CodexDesktopLocationResolver locationResolver)
{
    public AgentSessionEvent ToSessionEvent(CodexAppServerThread thread, string lastEvent)
    {
        var locations = locationResolver.Resolve(thread, DateTimeOffset.UtcNow);
        var phase = PhaseFromThread(thread);
        return new AgentSessionEvent(
            Key: new SessionKey(AgentIds.Codex, thread.Id),
            AgentId: AgentIds.Codex,
            ExternalSessionId: thread.Id,
            Provider: AgentIds.Codex,
            Kind: AgentSessionEventKind.Snapshot,
            Source: new AgentSessionEventSource("codex.app-server", thread.Path),
            Phase: phase,
            Cwd: thread.Cwd,
            Title: thread.Name,
            Preview: thread.Preview ?? thread.Source,
            CurrentAction: CurrentAction(thread, phase),
            CurrentToolName: null,
            CurrentActionUpdatedAt: phase is null ? null : thread.UpdatedAt,
            LastEvent: lastEvent,
            LastToolName: null,
            SourcePath: thread.Path,
            Location: locations.FirstOrDefault(),
            CandidateLocations: locations,
            LocationHint: new SessionLocationHint(
                WorkingDirectory: thread.Cwd,
                Process: null,
                Terminal: null,
                SourceApp: "codex.app-server",
                ObservedAt: thread.UpdatedAt),
            CreatedAt: thread.CreatedAt,
            ObservedAt: thread.UpdatedAt);
    }

    private static SessionPhase? PhaseFromThread(CodexAppServerThread thread)
    {
        if (string.Equals(thread.StatusType, "notLoaded", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return CodexAppServerProtocol.PhaseFromStatus(thread.StatusType, thread.ActiveFlags);
    }

    private static string? CurrentAction(CodexAppServerThread thread, SessionPhase? phase)
    {
        return phase switch
        {
            SessionPhase.WaitingForApproval => "Codex waiting for approval",
            SessionPhase.WaitingForInput => "Codex done",
            SessionPhase.Processing => thread.Preview ?? "Codex running",
            SessionPhase.Idle => "Codex idle",
            _ => null
        };
    }
}
