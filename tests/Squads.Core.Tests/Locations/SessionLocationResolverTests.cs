using Squads.Core.Contracts;
using Squads.Core.Locations;

namespace Squads.Core.Tests.Locations;

public sealed class SessionLocationResolverTests
{
    [Fact]
    public void Resolve_DetectsWindowsTerminalLocationFromHookContext()
    {
        var observedAt = DateTimeOffset.Parse("2026-04-29T12:00:00Z");
        var context = new SessionLocationContext(
            WorkingDirectory: "D:\\Workspace\\Squads",
            Process: new HookProcessInfo(
                Pid: 987654,
                ParentPid: 987655,
                ProcessName: "Squads",
                ExecutablePath: "D:\\Workspace\\Squads\\Squads.exe",
                Arguments: []),
            Terminal: new HookTerminalInfo(
                SessionName: "{profile}",
                WindowsTerminalSession: "{terminal-session}",
                TerminalProgram: null,
                IsInputRedirected: true,
                IsOutputRedirected: true),
            ObservedAt: observedAt);

        var resolution = SessionLocationResolver.CreateDefault().Resolve(context);

        var location = Assert.Single(resolution.Candidates);
        Assert.Equal(location, resolution.Primary);
        Assert.Equal(SessionLocationKind.WindowsTerminal, location.Kind);
        Assert.Equal(987655, location.ProcessId);
        Assert.Equal("D:\\Workspace\\Squads", location.WorkingDirectory);
        Assert.Equal(SessionLocationConfidence.Medium, location.Confidence);
        Assert.Equal(observedAt, location.ObservedAt);
    }
}
