using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Monitor.Hooks;

internal sealed class HookEnvelopeMapper
{
    public HookEnvelope FromHookDeliveryPayload(JsonElement body)
    {
        var payload = JsonElementReader.FindObject(body, "payload");
        var metadata = JsonElementReader.FindObject(body, "metadata");
        var eventType = JsonElementReader.FirstString(
            JsonElementReader.FindString(body, "eventType"),
            JsonElementReader.FindString(payload, "hook_event_name"),
            JsonElementReader.FindString(payload, "event_type"),
            JsonElementReader.FindString(payload, "type"));
        var sessionId = JsonElementReader.FirstString(
            JsonElementReader.FindString(body, "sessionId"),
            JsonElementReader.FindString(payload, "thread_id"),
            JsonElementReader.FindString(payload, "threadId"),
            JsonElementReader.FindString(payload, "session_id"),
            JsonElementReader.FindString(payload, "conversationId"),
            JsonElementReader.FindString(metadata, "thread_id"),
            JsonElementReader.FindString(metadata, "threadId"),
            JsonElementReader.FindString(metadata, "session_id"));
        var cwd = JsonElementReader.FirstString(
            JsonElementReader.FindString(body, "cwd"),
            JsonElementReader.FindString(payload, "cwd"),
            JsonElementReader.FindString(metadata, "cwd"));
        var toolName = JsonElementReader.FirstString(
            JsonElementReader.FindString(payload, "tool_name"),
            JsonElementReader.FindString(metadata, "tool_name"));
        var location = CreateLocation(body, cwd);

        return new HookEnvelope(
            Provider: JsonElementReader.FindString(body, "provider") ?? "codex",
            EventType: eventType,
            ExternalSessionId: sessionId,
            Cwd: cwd,
            ToolName: toolName,
            Source: JsonElementReader.FindString(body, "source"),
            Location: location,
            CandidateLocations: location is null ? [] : [location],
            ReceivedAt: DateTimeOffset.UtcNow);
    }

    private static SessionLocation? CreateLocation(JsonElement body, string? cwd)
    {
        var process = JsonElementReader.FindObject(body, "process");
        var terminal = JsonElementReader.FindObject(body, "terminal");
        var processId = FindInt(process, "parentPid") ?? FindInt(process, "pid");
        var processName = JsonElementReader.FindString(process, "processName");
        var executablePath = JsonElementReader.FindString(process, "executablePath");
        var terminalProfile = JsonElementReader.FindString(terminal, "sessionName");
        var terminalSessionId = JsonElementReader.FindString(terminal, "windowsTerminalSession");

        if (processId is null
            && string.IsNullOrWhiteSpace(processName)
            && string.IsNullOrWhiteSpace(executablePath)
            && string.IsNullOrWhiteSpace(cwd)
            && string.IsNullOrWhiteSpace(terminalProfile)
            && string.IsNullOrWhiteSpace(terminalSessionId))
        {
            return null;
        }

        return new SessionLocation(
            Kind: InferLocationKind(processName, executablePath, terminalSessionId),
            ProcessId: processId,
            WindowHandle: null,
            ProcessName: processName,
            ExecutablePath: executablePath,
            WindowTitle: null,
            WorkingDirectory: cwd,
            AppUserModelId: null,
            TerminalProfile: terminalProfile,
            TerminalSessionId: terminalSessionId,
            Confidence: processId is not null || !string.IsNullOrWhiteSpace(terminalSessionId)
                ? SessionLocationConfidence.Medium
                : SessionLocationConfidence.Low,
            Reason: "Derived from hook process and terminal metadata.",
            ObservedAt: DateTimeOffset.UtcNow);
    }

    private static int? FindInt(JsonElement? element, string name)
    {
        if (element is null || !JsonElementReader.TryGetProperty(element.Value, name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var parsed) => parsed,
            JsonValueKind.String when int.TryParse(value.GetString(), out var parsed) => parsed,
            _ => null
        };
    }

    private static SessionLocationKind InferLocationKind(
        string? processName,
        string? executablePath,
        string? terminalSessionId)
    {
        if (!string.IsNullOrWhiteSpace(terminalSessionId))
        {
            return SessionLocationKind.WindowsTerminal;
        }

        var name = $"{processName} {executablePath}".ToLowerInvariant();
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
