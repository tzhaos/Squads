using Squads.Core.Contracts;
using Squads.Core.Locations;

namespace Squads.Core.Monitor.Codex;

internal sealed class CodexDesktopLocationResolver(
    IWindowsProcessSnapshotProvider processSnapshots,
    IWindowsWindowSnapshotProvider windowSnapshots)
{
    public CodexDesktopLocationResolver()
        : this(new WindowsProcessSnapshotProvider(), new WindowsWindowSnapshotProvider())
    {
    }

    public IReadOnlyList<SessionLocation> Resolve(CodexThreadState thread, DateTimeOffset observedAt)
    {
        var processes = processSnapshots.GetProcesses().ToDictionary(process => process.ProcessId);
        var windows = windowSnapshots.GetWindows();
        var candidates = new List<SessionLocation>();

        AddWindowCandidates(
            candidates,
            thread,
            observedAt,
            processes,
            windows,
            IsCodexProcess,
            SessionLocationKind.CodexDesktop,
            SessionLocationConfidence.High,
            "Matched a visible Codex Desktop window from the Codex state store.");

        if (IsVsCodeSource(thread.Source))
        {
            AddWindowCandidates(
                candidates,
                thread,
                observedAt,
                processes,
                windows,
                IsVsCodeProcess,
                SessionLocationKind.VSCode,
                SessionLocationConfidence.Medium,
                "Matched a visible VS Code window from the Codex state store source.");
        }

        if (!string.IsNullOrWhiteSpace(thread.WorkingDirectory))
        {
            candidates.Add(new SessionLocation(
                Kind: SessionLocationKind.Unknown,
                ProcessId: null,
                WindowHandle: null,
                ProcessName: null,
                ExecutablePath: null,
                WindowTitle: null,
                WorkingDirectory: thread.WorkingDirectory,
                AppUserModelId: null,
                TerminalProfile: null,
                TerminalSessionId: null,
                Confidence: SessionLocationConfidence.Low,
                Reason: "Codex state store provided the session working directory.",
                ObservedAt: observedAt));
        }

        return candidates
            .DistinctBy(LocationIdentity)
            .OrderByDescending(location => location.Confidence)
            .ThenBy(location => location.WindowHandle is null)
            .ToArray();
    }

    private static void AddWindowCandidates(
        List<SessionLocation> candidates,
        CodexThreadState thread,
        DateTimeOffset observedAt,
        IReadOnlyDictionary<int, WindowsProcessSnapshot> processes,
        IReadOnlyList<WindowsWindowSnapshot> windows,
        Func<WindowsProcessSnapshot, bool> processPredicate,
        SessionLocationKind kind,
        SessionLocationConfidence confidence,
        string reason)
    {
        foreach (var window in windows)
        {
            if (!processes.TryGetValue(window.ProcessId, out var process) || !processPredicate(process))
            {
                continue;
            }

            candidates.Add(new SessionLocation(
                Kind: kind,
                ProcessId: process.ProcessId,
                WindowHandle: window.WindowHandle.ToInt64(),
                ProcessName: process.ProcessName,
                ExecutablePath: process.ExecutablePath,
                WindowTitle: window.Title,
                WorkingDirectory: thread.WorkingDirectory,
                AppUserModelId: null,
                TerminalProfile: null,
                TerminalSessionId: null,
                Confidence: confidence,
                Reason: reason,
                ObservedAt: observedAt));
        }
    }

    private static string LocationIdentity(SessionLocation location)
    {
        return location.WindowHandle is { } handle && handle != 0
            ? $"window:{handle}"
            : location.ProcessId is { } processId
                ? $"process:{processId}"
                : $"cwd:{location.WorkingDirectory}";
    }

    private static bool IsCodexProcess(WindowsProcessSnapshot process)
    {
        var name = (process.ProcessName ?? string.Empty).Trim();
        return string.Equals(name, "Codex", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "codex", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsVsCodeProcess(WindowsProcessSnapshot process)
    {
        return string.Equals(
            (process.ProcessName ?? string.Empty).Trim(),
            "Code",
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsVsCodeSource(string? source)
    {
        return string.Equals(source, "vscode", StringComparison.OrdinalIgnoreCase);
    }
}
