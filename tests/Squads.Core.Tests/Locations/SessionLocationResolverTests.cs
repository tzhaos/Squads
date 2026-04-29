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
                Pid: 10,
                ParentPid: 20,
                ProcessName: "Squads",
                ExecutablePath: "D:\\Workspace\\Squads\\Squads.exe",
                Arguments: []),
            Terminal: new HookTerminalInfo(
                SessionName: "{profile}",
                WindowsTerminalSession: "{terminal-session}",
                IsInputRedirected: true,
                IsOutputRedirected: true),
            ObservedAt: observedAt);

        var resolution = SessionLocationResolver.CreateDefault().Resolve(context);

        var location = Assert.Single(resolution.Candidates);
        Assert.Equal(location, resolution.Primary);
        Assert.Equal(SessionLocationKind.WindowsTerminal, location.Kind);
        Assert.Equal(20, location.ProcessId);
        Assert.Equal("D:\\Workspace\\Squads", location.WorkingDirectory);
        Assert.Equal(SessionLocationConfidence.Medium, location.Confidence);
        Assert.Equal(observedAt, location.ObservedAt);
    }
}
