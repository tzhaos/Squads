using Squads.Core.Contracts;

namespace Squads.Core.Monitor.Sessions;

internal static class SessionPhaseResolver
{
    public static SessionPhase FromHook(string? eventType)
    {
        return eventType switch
        {
            "SessionEnd" => SessionPhase.Ended,
            "SubagentStop" => SessionPhase.Ended,
            "PermissionRequest" => SessionPhase.WaitingForApproval,
            "PreCompact" => SessionPhase.Compacting,
            "Stop" => SessionPhase.WaitingForInput,
            "SessionStart" => SessionPhase.Processing,
            "UserPromptSubmit" => SessionPhase.Processing,
            "PreToolUse" => SessionPhase.Processing,
            "PostToolUse" => SessionPhase.Processing,
            _ => SessionPhase.Processing
        };
    }
}
