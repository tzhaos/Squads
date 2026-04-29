using Squads.Core.Contracts;

namespace Squads.Core.Locations;

internal sealed class HookMetadataLocationDetector : ISessionLocationDetector
{
    public string DetectorId => "hook-metadata";

    public IReadOnlyList<SessionLocation> Detect(SessionLocationContext context)
    {
        var processId = context.Process?.Pid;
        if (processId is null
            && string.IsNullOrWhiteSpace(context.Process?.ProcessName)
            && string.IsNullOrWhiteSpace(context.Process?.ExecutablePath)
            && string.IsNullOrWhiteSpace(context.WorkingDirectory)
            && string.IsNullOrWhiteSpace(context.Terminal?.SessionName)
            && string.IsNullOrWhiteSpace(context.Terminal?.WindowsTerminalSession)
            && string.IsNullOrWhiteSpace(context.Terminal?.TerminalProgram)
            && string.IsNullOrWhiteSpace(context.SourceApp))
        {
            return [];
        }

        return
        [
            new SessionLocation(
                Kind: InferLocationKind(context.Process, context.Terminal, context.SourceApp),
                ProcessId: processId,
                WindowHandle: null,
                ProcessName: context.Process?.ProcessName,
                ExecutablePath: context.Process?.ExecutablePath,
                WindowTitle: null,
                WorkingDirectory: context.WorkingDirectory,
                AppUserModelId: null,
                TerminalProfile: context.Terminal?.SessionName,
                TerminalSessionId: context.Terminal?.WindowsTerminalSession,
                Confidence: processId is not null || !string.IsNullOrWhiteSpace(context.Terminal?.WindowsTerminalSession)
                    ? SessionLocationConfidence.Medium
                    : SessionLocationConfidence.Low,
                Reason: "Derived from hook process and terminal metadata.",
                ObservedAt: context.ObservedAt)
        ];
    }

    private static SessionLocationKind InferLocationKind(
        HookProcessInfo? process,
        HookTerminalInfo? terminal,
        string? sourceApp)
    {
        if (!string.IsNullOrWhiteSpace(terminal?.WindowsTerminalSession))
        {
            return SessionLocationKind.WindowsTerminal;
        }

        var name = $"{process?.ProcessName} {process?.ExecutablePath} {terminal?.TerminalProgram} {sourceApp}".ToLowerInvariant();
        if (name.Contains("powershell") || name.Contains("pwsh"))
        {
            return SessionLocationKind.PowerShell;
        }

        if (name.Contains("cmd.exe"))
        {
            return SessionLocationKind.Cmd;
        }

        if (name.Contains("code.exe"))
        {
            return SessionLocationKind.VSCode;
        }

        if (name.Contains("codex"))
        {
            return SessionLocationKind.CodexDesktop;
        }

        if (name.Contains("claude"))
        {
            return SessionLocationKind.ClaudeDesktop;
        }

        return SessionLocationKind.Other;
    }
}
