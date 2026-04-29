using Squads.Core.Contracts;

namespace Squads.Core.Locations;

internal sealed class WindowsSessionLocationDetector(
    IWindowsProcessSnapshotProvider processSnapshots,
    IWindowsWindowSnapshotProvider windowSnapshots) : ISessionLocationDetector
{
    private const int MaxAncestorDepth = 24;

    public WindowsSessionLocationDetector()
        : this(new WindowsProcessSnapshotProvider(), new WindowsWindowSnapshotProvider())
    {
    }

    public string DetectorId => "windows-session-location";

    public IReadOnlyList<SessionLocation> Detect(SessionLocationContext context)
    {
        var seedProcessIds = SeedProcessIds(context).ToArray();
        if (seedProcessIds.Length == 0)
        {
            return [];
        }

        var processes = processSnapshots.GetProcesses().ToDictionary(process => process.ProcessId);
        var windows = windowSnapshots.GetWindows();
        var ancestors = Ancestors(seedProcessIds, processes).ToArray();
        if (ancestors.Length == 0)
        {
            return [];
        }

        var candidates = new List<SessionLocation>();
        AddAncestorWindowCandidates(context, ancestors, windows, candidates);
        AddTerminalHintWindowCandidates(context, windows, processes, candidates);
        AddProcessFallbackCandidate(context, ancestors, candidates);

        return Deduplicate(candidates);
    }

    private static IEnumerable<int> SeedProcessIds(SessionLocationContext context)
    {
        if (context.Process?.ParentPid is > 0)
        {
            yield return context.Process.ParentPid.Value;
        }

        if (context.Process?.Pid is > 0)
        {
            yield return context.Process.Pid;
        }
    }

    private static IEnumerable<WindowsProcessSnapshot> Ancestors(
        IReadOnlyList<int> seedProcessIds,
        IReadOnlyDictionary<int, WindowsProcessSnapshot> processes)
    {
        var visited = new HashSet<int>();
        foreach (var seedProcessId in seedProcessIds)
        {
            var current = seedProcessId;
            for (var depth = 0; depth < MaxAncestorDepth && current > 0; depth++)
            {
                if (!visited.Add(current) || !processes.TryGetValue(current, out var process))
                {
                    break;
                }

                yield return process;
                current = process.ParentProcessId ?? 0;
            }
        }
    }

    private static void AddAncestorWindowCandidates(
        SessionLocationContext context,
        IReadOnlyList<WindowsProcessSnapshot> ancestors,
        IReadOnlyList<WindowsWindowSnapshot> windows,
        List<SessionLocation> candidates)
    {
        foreach (var ancestor in ancestors)
        {
            if (!IsUsefulHostProcess(ancestor))
            {
                continue;
            }

            foreach (var window in windows.Where(window => window.ProcessId == ancestor.ProcessId))
            {
                candidates.Add(CreateWindowLocation(
                    context,
                    ancestor,
                    window,
                    ConfidenceForAncestorWindow(ancestor),
                    "Matched a visible window owned by the hook process ancestry."));
            }
        }
    }

    private static void AddTerminalHintWindowCandidates(
        SessionLocationContext context,
        IReadOnlyList<WindowsWindowSnapshot> windows,
        IReadOnlyDictionary<int, WindowsProcessSnapshot> processes,
        List<SessionLocation> candidates)
    {
        if (string.IsNullOrWhiteSpace(context.Terminal?.WindowsTerminalSession)
            && !IsVisualStudioCodeTerminal(context.Terminal?.TerminalProgram))
        {
            return;
        }

        foreach (var window in windows)
        {
            if (!processes.TryGetValue(window.ProcessId, out var process))
            {
                continue;
            }

            if (!IsLikelyTerminalHintMatch(context.Terminal, process))
            {
                continue;
            }

            candidates.Add(CreateWindowLocation(
                context,
                process,
                window,
                SessionLocationConfidence.Medium,
                "Matched a visible terminal or IDE window from hook terminal hints."));
        }
    }

    private static void AddProcessFallbackCandidate(
        SessionLocationContext context,
        IReadOnlyList<WindowsProcessSnapshot> ancestors,
        List<SessionLocation> candidates)
    {
        var process = ancestors.FirstOrDefault(IsUsefulHostProcess) ?? ancestors.FirstOrDefault();
        if (process is null || process.ProcessId <= 0)
        {
            return;
        }

        candidates.Add(new SessionLocation(
            Kind: InferLocationKind(process, context.Terminal),
            ProcessId: process.ProcessId,
            WindowHandle: null,
            ProcessName: process.ProcessName,
            ExecutablePath: process.ExecutablePath,
            WindowTitle: null,
            WorkingDirectory: context.WorkingDirectory,
            AppUserModelId: null,
            TerminalProfile: context.Terminal?.SessionName,
            TerminalSessionId: context.Terminal?.WindowsTerminalSession,
            Confidence: SessionLocationConfidence.Medium,
            Reason: "Matched a process from the hook process ancestry; no visible top-level window was available yet.",
            ObservedAt: context.ObservedAt));
    }

    private static SessionLocation CreateWindowLocation(
        SessionLocationContext context,
        WindowsProcessSnapshot process,
        WindowsWindowSnapshot window,
        SessionLocationConfidence confidence,
        string reason)
    {
        return new SessionLocation(
            Kind: InferLocationKind(process, context.Terminal),
            ProcessId: process.ProcessId,
            WindowHandle: window.WindowHandle.ToInt64(),
            ProcessName: process.ProcessName,
            ExecutablePath: process.ExecutablePath,
            WindowTitle: window.Title,
            WorkingDirectory: context.WorkingDirectory,
            AppUserModelId: null,
            TerminalProfile: context.Terminal?.SessionName,
            TerminalSessionId: context.Terminal?.WindowsTerminalSession,
            Confidence: confidence,
            Reason: reason,
            ObservedAt: context.ObservedAt);
    }

    private static SessionLocationConfidence ConfidenceForAncestorWindow(WindowsProcessSnapshot process)
    {
        return IsUsefulHostProcess(process)
            ? SessionLocationConfidence.High
            : SessionLocationConfidence.Medium;
    }

    private static IReadOnlyList<SessionLocation> Deduplicate(IEnumerable<SessionLocation> candidates)
    {
        var byIdentity = new Dictionary<string, SessionLocation>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in candidates)
        {
            var key = candidate.WindowHandle is { } handle && handle != 0
                ? $"window:{handle}"
                : $"process:{candidate.ProcessId}";
            if (!byIdentity.TryGetValue(key, out var existing)
                || candidate.Confidence > existing.Confidence)
            {
                byIdentity[key] = candidate;
            }
        }

        return byIdentity.Values
            .OrderByDescending(location => location.Confidence)
            .ThenBy(location => location.WindowHandle is null)
            .ToArray();
    }

    private static bool IsLikelyTerminalHintMatch(HookTerminalInfo? terminal, WindowsProcessSnapshot process)
    {
        if (!string.IsNullOrWhiteSpace(terminal?.WindowsTerminalSession) && IsWindowsTerminalProcess(process))
        {
            return true;
        }

        return IsVisualStudioCodeTerminal(terminal?.TerminalProgram) && IsVsCodeProcess(process);
    }

    private static bool IsUsefulHostProcess(WindowsProcessSnapshot process)
    {
        return IsWindowsTerminalProcess(process)
            || IsVsCodeProcess(process)
            || NameContains(process, "cursor")
            || NameContains(process, "cmd")
            || NameContains(process, "powershell")
            || NameContains(process, "pwsh")
            || NameContains(process, "codex")
            || NameContains(process, "claude");
    }

    private static SessionLocationKind InferLocationKind(
        WindowsProcessSnapshot process,
        HookTerminalInfo? terminal)
    {
        if (IsVisualStudioCodeTerminal(terminal?.TerminalProgram))
        {
            return SessionLocationKind.VSCode;
        }

        if (!string.IsNullOrWhiteSpace(terminal?.WindowsTerminalSession) || IsWindowsTerminalProcess(process))
        {
            return SessionLocationKind.WindowsTerminal;
        }

        if (IsVsCodeProcess(process))
        {
            return SessionLocationKind.VSCode;
        }

        if (NameContains(process, "powershell") || NameContains(process, "pwsh"))
        {
            return SessionLocationKind.PowerShell;
        }

        if (NameContains(process, "cmd"))
        {
            return SessionLocationKind.Cmd;
        }

        if (NameContains(process, "codex"))
        {
            return SessionLocationKind.CodexDesktop;
        }

        if (NameContains(process, "claude"))
        {
            return SessionLocationKind.ClaudeDesktop;
        }

        if (NameContains(process, "chrome") || NameContains(process, "msedge"))
        {
            return SessionLocationKind.Browser;
        }

        return SessionLocationKind.Other;
    }

    private static bool IsWindowsTerminalProcess(WindowsProcessSnapshot process)
    {
        var processName = (process.ProcessName ?? string.Empty).Trim();
        return string.Equals(processName, "WindowsTerminal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(processName, "wt", StringComparison.OrdinalIgnoreCase)
            || NameContains(process, "WindowsTerminal.exe");
    }

    private static bool IsVsCodeProcess(WindowsProcessSnapshot process)
    {
        var processName = (process.ProcessName ?? string.Empty).Trim();
        return string.Equals(processName, "Code", StringComparison.OrdinalIgnoreCase)
            || NameContains(process, "vscode")
            || NameContains(process, "cursor");
    }

    private static bool IsVisualStudioCodeTerminal(string? terminalProgram)
    {
        return string.Equals(terminalProgram, "vscode", StringComparison.OrdinalIgnoreCase);
    }

    private static bool NameContains(WindowsProcessSnapshot process, string value)
    {
        var haystack = $"{process.ProcessName} {process.ExecutablePath}".ToLowerInvariant();
        return haystack.Contains(value, StringComparison.OrdinalIgnoreCase);
    }
}
