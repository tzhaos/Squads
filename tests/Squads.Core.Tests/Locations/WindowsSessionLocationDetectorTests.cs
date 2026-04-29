using Squads.Core.Contracts;
using Squads.Core.Locations;

namespace Squads.Core.Tests.Locations;

public sealed class WindowsSessionLocationDetectorTests
{
    [Fact]
    public void Detect_ChoosesAncestorTerminalWindow()
    {
        var observedAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var detector = CreateDetector(
            processes:
            [
                new WindowsProcessSnapshot(10, 20, "Squads", "D:\\Tools\\Squads.exe"),
                new WindowsProcessSnapshot(20, 30, "codex", "C:\\Users\\me\\AppData\\Local\\codex.exe"),
                new WindowsProcessSnapshot(30, 40, "pwsh", "C:\\Program Files\\PowerShell\\7\\pwsh.exe"),
                new WindowsProcessSnapshot(40, null, "WindowsTerminal", "C:\\Program Files\\WindowsApps\\WindowsTerminal.exe")
            ],
            windows:
            [
                new WindowsWindowSnapshot(123, 40, "Squads - PowerShell", "CASCADIA_HOSTING_WINDOW_CLASS")
            ]);
        var context = new SessionLocationContext(
            WorkingDirectory: "D:\\Workspace\\Squads",
            Process: new HookProcessInfo(
                Pid: 10,
                ParentPid: 20,
                ProcessName: "Squads",
                ExecutablePath: "D:\\Tools\\Squads.exe",
                Arguments: []),
            Terminal: new HookTerminalInfo(
                SessionName: "{profile}",
                WindowsTerminalSession: "{terminal-session}",
                TerminalProgram: null,
                IsInputRedirected: true,
                IsOutputRedirected: true),
            ObservedAt: observedAt);

        var locations = detector.Detect(context);

        var location = Assert.Single(locations, location => location.WindowHandle == 123);
        Assert.Equal(SessionLocationKind.WindowsTerminal, location.Kind);
        Assert.Equal(40, location.ProcessId);
        Assert.Equal("WindowsTerminal", location.ProcessName);
        Assert.Equal("Squads - PowerShell", location.WindowTitle);
        Assert.Equal(SessionLocationConfidence.High, location.Confidence);
        Assert.Equal("D:\\Workspace\\Squads", location.WorkingDirectory);
        Assert.Equal("{terminal-session}", location.TerminalSessionId);
        Assert.Equal(observedAt, location.ObservedAt);
    }

    [Fact]
    public void Detect_UsesTerminalHintWhenProcessTreeHasNoWindow()
    {
        var detector = CreateDetector(
            processes:
            [
                new WindowsProcessSnapshot(10, 20, "Squads", "D:\\Tools\\Squads.exe"),
                new WindowsProcessSnapshot(20, null, "codex", "C:\\Users\\me\\AppData\\Local\\codex.exe"),
                new WindowsProcessSnapshot(40, null, "WindowsTerminal", "C:\\Program Files\\WindowsApps\\WindowsTerminal.exe")
            ],
            windows:
            [
                new WindowsWindowSnapshot(123, 40, "Squads - PowerShell", "CASCADIA_HOSTING_WINDOW_CLASS")
            ]);
        var context = new SessionLocationContext(
            WorkingDirectory: "D:\\Workspace\\Squads",
            Process: new HookProcessInfo(
                Pid: 10,
                ParentPid: 20,
                ProcessName: "Squads",
                ExecutablePath: "D:\\Tools\\Squads.exe",
                Arguments: []),
            Terminal: new HookTerminalInfo(
                SessionName: "{profile}",
                WindowsTerminalSession: "{terminal-session}",
                TerminalProgram: null,
                IsInputRedirected: true,
                IsOutputRedirected: true),
            ObservedAt: DateTimeOffset.Parse("2026-04-29T12:00:00Z"));

        var locations = detector.Detect(context);

        var location = Assert.Single(locations, location => location.WindowHandle == 123);
        Assert.Equal(SessionLocationKind.WindowsTerminal, location.Kind);
        Assert.Equal(SessionLocationConfidence.Medium, location.Confidence);
        Assert.Equal("Matched a visible terminal or IDE window from hook terminal hints.", location.Reason);
    }

    private static WindowsSessionLocationDetector CreateDetector(
        IReadOnlyList<WindowsProcessSnapshot> processes,
        IReadOnlyList<WindowsWindowSnapshot> windows)
    {
        return new WindowsSessionLocationDetector(
            new StaticWindowsProcessSnapshotProvider(processes),
            new StaticWindowsWindowSnapshotProvider(windows));
    }
}
