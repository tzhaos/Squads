using Squads.Core.Contracts;

namespace Squads.Core.Monitor.Codex;

internal sealed class CodexAppServerMapper(CodexDesktopLocationResolver locationResolver)
{
    public AgentSessionEvent ToSessionEvent(CodexAppServerThread thread, string lastEvent)
    {
        var locations = locationResolver.Resolve(thread, DateTimeOffset.UtcNow);
        return new AgentSessionEvent(
            Key: new SessionKey(AgentIds.Codex, thread.Id),
            AgentId: AgentIds.Codex,
            ExternalSessionId: thread.Id,
            Provider: AgentIds.Codex,
            Kind: AgentSessionEventKind.Snapshot,
            Source: new AgentSessionEventSource("codex.app-server", thread.Path),
            Phase: CodexAppServerProtocol.PhaseFromStatus(thread.StatusType, thread.ActiveFlags),
            Cwd: thread.Cwd,
            Title: thread.Name,
            Preview: thread.Preview ?? thread.Source,
            CurrentAction: CurrentAction(thread),
            CurrentToolName: null,
            CurrentActionUpdatedAt: thread.UpdatedAt,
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

    private static string CurrentAction(CodexAppServerThread thread)
    {
        return CodexAppServerProtocol.PhaseFromStatus(thread.StatusType, thread.ActiveFlags) switch
        {
            SessionPhase.WaitingForApproval => "Codex waiting for approval",
            SessionPhase.WaitingForInput => "Codex waiting for input",
            SessionPhase.Processing => "Codex active",
            _ => "Codex idle"
        };
    }
}
