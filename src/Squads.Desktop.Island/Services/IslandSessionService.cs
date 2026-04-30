using Squads.Core.Contracts;
using Squads.Core.LocalRpc;
using Squads.Desktop.Island.Models;

namespace Squads.Desktop.Island.Services;

public sealed class IslandSessionService
{
    private readonly LocalRpcClient client = new(null, TimeSpan.FromSeconds(2));

    public async Task<IReadOnlyList<IslandSession>> ReadActiveSessionsAsync()
    {
        var sessions = await client.ReadSessionsAsync(includeInactive: false);
        return sessions
            .OrderByDescending(IsUrgent)
            .ThenByDescending(session => session.LastActivity)
            .Select(Map)
            .ToArray();
    }

    public Task ActivateAsync(IslandSession session)
    {
        return client.ActivateLocationAsync(new SessionKey(session.AgentId, session.ExternalSessionId));
    }

    private static bool IsUrgent(SessionProjection session)
    {
        return session.Phase is SessionPhase.WaitingForApproval;
    }

    private static IslandSession Map(SessionProjection session)
    {
        return new IslandSession
        {
            Id = $"{session.AgentId}:{session.ExternalSessionId}",
            AgentId = session.AgentId,
            ExternalSessionId = session.ExternalSessionId,
            Title = string.IsNullOrWhiteSpace(session.Title)
                ? session.ExternalSessionId
                : session.Title,
            CurrentAction = session.CurrentAction,
            Agent = MapAgent(session.AgentId),
            Host = MapHost(session.Location),
            Status = MapStatus(session.Phase)
        };
    }

    private static AgentKind MapAgent(string agentId)
    {
        return agentId.ToLowerInvariant() switch
        {
            AgentIds.Claude => AgentKind.ClaudeCode,
            AgentIds.Codex => AgentKind.Codex,
            _ => AgentKind.OpenCode
        };
    }

    private static string MapHost(SessionLocation? location)
    {
        if (location is null)
        {
            return string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(location.TerminalProfile))
        {
            return location.TerminalProfile;
        }

        return location.Kind switch
        {
            SessionLocationKind.VSCode => "VS Code Terminal",
            SessionLocationKind.WindowsTerminal => "Windows Terminal",
            SessionLocationKind.CodexDesktop => "Codex App",
            SessionLocationKind.ClaudeDesktop => "Claude Desktop",
            _ when !string.IsNullOrWhiteSpace(location.ProcessName) => location.ProcessName,
            _ => string.Empty
        };
    }

    private static SessionStatus MapStatus(SessionPhase phase)
    {
        return phase switch
        {
            SessionPhase.WaitingForApproval => SessionStatus.NeedsYou,
            SessionPhase.Processing or SessionPhase.Compacting => SessionStatus.Running,
            SessionPhase.WaitingForInput or SessionPhase.Ended => SessionStatus.Done,
            _ => SessionStatus.Idle
        };
    }
}
