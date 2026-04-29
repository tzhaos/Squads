using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Hooks;

namespace Squads.Core.Tests.Monitor.Hooks;

public sealed class HookEnvelopeMapperTests
{
    [Fact]
    public void FromHookDeliveryPayload_DerivesLocationFromProcessAndTerminalMetadata()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "provider": "codex",
              "eventType": "PreToolUse",
              "sessionId": "session-1",
              "cwd": "D:\\Workspace\\Squads",
              "process": {
                "pid": 987654,
                "parentPid": 987655,
                "processName": "Squads",
                "executablePath": "D:\\Workspace\\Squads\\Squads.exe"
              },
              "terminal": {
                "sessionName": "{profile}",
                "windowsTerminalSession": "{terminal-session}"
              },
              "payload": {
                "tool_name": "shell_command"
              }
            }
            """);

        var hook = new HookEnvelopeMapper().FromHookDeliveryPayload(document.RootElement);

        Assert.Equal("session-1", hook.ExternalSessionId);
        Assert.NotNull(hook.Location);
        Assert.Equal(SessionLocationKind.WindowsTerminal, hook.Location.Kind);
        Assert.Equal(987655, hook.Location.ProcessId);
        Assert.Equal("D:\\Workspace\\Squads", hook.Location.WorkingDirectory);
        Assert.Equal("{profile}", hook.Location.TerminalProfile);
        Assert.Equal("{terminal-session}", hook.Location.TerminalSessionId);
        Assert.Equal(SessionLocationConfidence.Medium, hook.Location.Confidence);
        Assert.Single(hook.CandidateLocations);
    }
}
