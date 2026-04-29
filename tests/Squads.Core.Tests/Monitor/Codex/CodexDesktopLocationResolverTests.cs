using Squads.Core.Contracts;
using Squads.Core.Locations;
using Squads.Core.Monitor.Codex;

namespace Squads.Core.Tests.Monitor.Codex;

public sealed class CodexDesktopLocationResolverTests
{
    [Fact]
    public void Resolve_PrefersVisibleCodexDesktopWindow()
    {
        var observedAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var resolver = new CodexDesktopLocationResolver(
            new StaticWindowsProcessSnapshotProvider(
            [
                new WindowsProcessSnapshot(100, null, "Codex", "C:\\Program Files\\WindowsApps\\OpenAI.Codex\\codex.exe"),
                new WindowsProcessSnapshot(200, null, "Code", "C:\\Users\\me\\AppData\\Local\\Programs\\Microsoft VS Code\\Code.exe")
            ]),
            new StaticWindowsWindowSnapshotProvider(
            [
                new WindowsWindowSnapshot(123, 100, "Codex", "Chrome_WidgetWin_1"),
                new WindowsWindowSnapshot(456, 200, "Squads - Visual Studio Code", "Chrome_WidgetWin_1")
            ]));

        var locations = resolver.Resolve(
            new CodexThreadState(
                ThreadId: "thread-1",
                Title: "Fix stale rollout state merge",
                WorkingDirectory: "D:\\Workspace\\Squads",
                Source: "vscode",
                TranscriptPath: null,
                CreatedAt: observedAt.AddMinutes(-5),
                UpdatedAt: observedAt),
            observedAt);

        Assert.Equal(SessionLocationKind.CodexDesktop, locations[0].Kind);
        Assert.Equal(123, locations[0].WindowHandle);
        Assert.Equal(SessionLocationConfidence.High, locations[0].Confidence);
        Assert.Contains(locations, location => location.Kind == SessionLocationKind.VSCode);
        Assert.Contains(locations, location => location.WorkingDirectory == "D:\\Workspace\\Squads");
    }
}
