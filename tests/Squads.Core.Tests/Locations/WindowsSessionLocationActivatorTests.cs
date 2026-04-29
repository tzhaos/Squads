using Squads.Core.Contracts;
using Squads.Core.Locations;

namespace Squads.Core.Tests.Locations;

public sealed class WindowsSessionLocationActivatorTests
{
    [Fact]
    public void CanActivate_ReturnsFalseWithoutWindowOrProcess()
    {
        var activator = new WindowsSessionLocationActivator();

        Assert.False(activator.CanActivate(CreateLocation(processId: null, windowHandle: null)));
    }

    [Fact]
    public void CanActivate_ReturnsTrueWithWindowHandle()
    {
        var activator = new WindowsSessionLocationActivator();

        Assert.True(activator.CanActivate(CreateLocation(processId: null, windowHandle: 123)));
    }

    [Fact]
    public void CanActivate_ReturnsTrueWithPositiveProcessId()
    {
        var activator = new WindowsSessionLocationActivator();

        Assert.True(activator.CanActivate(CreateLocation(processId: 123, windowHandle: null)));
    }

    [Fact]
    public void CanActivate_ReturnsFalseWithZeroProcessId()
    {
        var activator = new WindowsSessionLocationActivator();

        Assert.False(activator.CanActivate(CreateLocation(processId: 0, windowHandle: null)));
    }

    [Fact]
    public async Task ActivateAsync_FailsClearlyWithoutWindowOrProcess()
    {
        var activator = new WindowsSessionLocationActivator();

        var result = await activator.ActivateAsync(
            CreateLocation(processId: null, windowHandle: null),
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("No activatable window was found for the session location.", result.Message);
    }

    private static SessionLocation CreateLocation(int? processId, long? windowHandle)
    {
        return new SessionLocation(
            Kind: SessionLocationKind.Other,
            ProcessId: processId,
            WindowHandle: windowHandle,
            ProcessName: null,
            ExecutablePath: null,
            WindowTitle: null,
            WorkingDirectory: "D:\\Workspace\\Squads",
            AppUserModelId: null,
            TerminalProfile: null,
            TerminalSessionId: null,
            Confidence: SessionLocationConfidence.Low,
            Reason: "test",
            ObservedAt: DateTimeOffset.UtcNow);
    }
}
