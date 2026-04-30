using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Hooks;

internal sealed class HookEnvelopeMapper
{
    public AgentSessionEvent FromHookDeliveryPayload(JsonElement body)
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
        var title = JsonElementReader.FirstString(
            JsonElementReader.FindString(body, "title"),
            JsonElementReader.FindString(payload, "title"),
            JsonElementReader.FindString(payload, "session_title"),
            JsonElementReader.FindString(payload, "sessionTitle"),
            JsonElementReader.FindString(metadata, "title"),
            JsonElementReader.FindString(metadata, "session_title"),
            JsonElementReader.FindString(metadata, "sessionTitle"));
        var sourcePath = JsonElementReader.FirstString(
            JsonElementReader.FindString(body, "sourcePath"),
            JsonElementReader.FindString(payload, "transcript_path"),
            JsonElementReader.FindString(payload, "transcriptPath"),
            JsonElementReader.FindString(metadata, "transcript_path"),
            JsonElementReader.FindString(metadata, "transcriptPath"));
        var toolName = JsonElementReader.FirstString(
            JsonElementReader.FindString(payload, "tool_name"),
            JsonElementReader.FindString(payload, "toolName"),
            JsonElementReader.FindString(metadata, "tool_name"),
            JsonElementReader.FindString(metadata, "toolName"));

        var agentId = JsonElementReader.FindString(body, "provider") ?? AgentIds.Codex;
        var normalizedSessionId = NormalizeSessionId(sessionId, sourcePath);
        var externalSessionId = string.IsNullOrWhiteSpace(normalizedSessionId)
            ? $"hook:{cwd ?? "unknown"}"
            : normalizedSessionId;
        var receivedAt = DateTimeOffset.UtcNow;
        var locationHint = CreateLocationHint(body, cwd, agentId, receivedAt);

        return new AgentSessionEvent(
            Key: new SessionKey(agentId, externalSessionId),
            AgentId: agentId,
            ExternalSessionId: externalSessionId,
            Provider: agentId,
            Kind: AgentSessionEventKind.Hook,
            Source: new AgentSessionEventSource("local-rpc.agent-event", sourcePath),
            Phase: SessionPhaseResolver.FromHook(eventType),
            Cwd: cwd,
            Title: title,
            Preview: toolName ?? eventType,
            CurrentAction: HookActionText(eventType, toolName),
            CurrentToolName: toolName,
            CurrentActionUpdatedAt: receivedAt,
            LastEvent: eventType,
            LastToolName: toolName,
            SourcePath: sourcePath,
            Location: null,
            CandidateLocations: [],
            LocationHint: locationHint,
            CreatedAt: receivedAt,
            ObservedAt: receivedAt);
    }

    private static string? NormalizeSessionId(string? sessionId, string? sourcePath)
    {
        var value = string.IsNullOrWhiteSpace(sessionId) ? sourcePath : sessionId;
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (LooksLikeTranscriptPath(value))
        {
            var fileName = Path.GetFileNameWithoutExtension(value);
            return string.IsNullOrWhiteSpace(fileName) ? value : fileName;
        }

        return value;
    }

    private static bool LooksLikeTranscriptPath(string value)
    {
        return value.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase)
            || value.Contains(Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || value.Contains(Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static SessionLocationHint CreateLocationHint(
        JsonElement body,
        string? cwd,
        string agentId,
        DateTimeOffset observedAt)
    {
        var process = JsonElementReader.FindObject(body, "process");
        var terminal = JsonElementReader.FindObject(body, "terminal");

        return new SessionLocationHint(
            WorkingDirectory: cwd,
            Process: process is null ? null : new HookProcessInfo(
                Pid: FindInt(process, "pid") ?? 0,
                ParentPid: FindInt(process, "parentPid"),
                ProcessName: JsonElementReader.FindString(process, "processName"),
                ExecutablePath: JsonElementReader.FindString(process, "executablePath"),
                Arguments: []),
            Terminal: terminal is null ? null : new HookTerminalInfo(
                SessionName: JsonElementReader.FindString(terminal, "sessionName"),
                WindowsTerminalSession: JsonElementReader.FindString(terminal, "windowsTerminalSession"),
                TerminalProgram: JsonElementReader.FindString(terminal, "terminalProgram"),
                IsInputRedirected: FindBool(terminal, "isInputRedirected"),
                IsOutputRedirected: FindBool(terminal, "isOutputRedirected")),
            SourceApp: JsonElementReader.FirstString(
                JsonElementReader.FindString(body, "source"),
                agentId),
            ObservedAt: observedAt);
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

    private static bool FindBool(JsonElement? element, string name)
    {
        if (element is null || !JsonElementReader.TryGetProperty(element.Value, name, out var value))
        {
            return false;
        }

        return value.ValueKind == JsonValueKind.True
            || (value.ValueKind == JsonValueKind.String
                && bool.TryParse(value.GetString(), out var parsed)
                && parsed);
    }

    private static string? HookActionText(string? eventType, string? toolName)
    {
        return eventType switch
        {
            "PermissionRequest" => $"Waiting for approval: {toolName ?? "tool"}",
            "PreToolUse" => $"Running {toolName ?? "tool"}",
            "PostToolUse" => $"Finished {toolName ?? "tool"}",
            "UserPromptSubmit" => "Thinking",
            "Stop" => "Done",
            "SessionStart" => "Starting",
            "SessionEnd" => "Done",
            "SubagentStop" => "Done",
            _ => toolName ?? eventType
        };
    }
}
