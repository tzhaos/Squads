using Squads.Core.Contracts;
using Squads.Core.Locations;

namespace Squads.Core.Monitor.Claude;

internal sealed class ClaudeSessionLocationResolver(
    IWindowsProcessSnapshotProvider processSnapshots,
    SessionLocationResolver resolver)
{
    public ClaudeSessionLocationResolver()
        : this(new WindowsProcessSnapshotProvider(), SessionLocationResolver.CreateDefault())
    {
    }

    public IReadOnlyList<SessionLocation> Resolve(ClaudeSessionState session, DateTimeOffset observedAt)
    {
        var process = processSnapshots
            .GetProcesses()
            .FirstOrDefault(process => process.ProcessId == session.ProcessId);
        if (process is null)
        {
            return [];
        }

        var resolution = resolver.Resolve(new SessionLocationContext(
            WorkingDirectory: session.WorkingDirectory,
            Process: new HookProcessInfo(
                Pid: process.ProcessId,
                ParentPid: process.ParentProcessId,
                ProcessName: process.ProcessName,
                ExecutablePath: process.ExecutablePath,
                Arguments: []),
            Terminal: null,
            ObservedAt: observedAt));

        return resolution.Candidates.Count > 0
            ? resolution.Candidates
            :
            [
                new SessionLocation(
                    Kind: SessionLocationKind.ClaudeDesktop,
                    ProcessId: process.ProcessId,
                    WindowHandle: null,
                    ProcessName: process.ProcessName,
                    ExecutablePath: process.ExecutablePath,
                    WindowTitle: null,
                    WorkingDirectory: session.WorkingDirectory,
                    AppUserModelId: null,
                    TerminalProfile: null,
                    TerminalSessionId: null,
                    Confidence: SessionLocationConfidence.Medium,
                    Reason: "Matched a live Claude session process.",
                    ObservedAt: observedAt)
            ];
    }
}
