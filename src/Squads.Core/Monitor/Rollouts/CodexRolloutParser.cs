using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Monitor.Rollouts;

internal sealed class CodexRolloutParser
{
    public CodexRolloutSnapshot? Parse(string path)
    {
        var fallbackId = ResolveSessionIdFromFileName(path);
        var sessionId = fallbackId;
        string? cwd = null;
        string? title = null;
        string? preview = null;
        string? currentAction = null;
        string? currentToolName = null;
        DateTimeOffset? currentActionUpdatedAt = null;
        string? lastEvent = null;
        string? lastToolName = null;
        var phase = SessionPhase.Idle;
        DateTimeOffset? createdAt = null;
        DateTimeOffset? lastActivity = null;

        foreach (var line in ReadSharedLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || !TryParse(line, out var json))
            {
                continue;
            }

            var timestamp = JsonElementReader.FindDateTimeOffset(json, "timestamp") ?? DateTimeOffset.UtcNow;
            createdAt ??= timestamp;
            lastActivity = timestamp;

            switch (JsonElementReader.FindString(json, "type"))
            {
                case "compacted":
                    lastEvent = "compacted";
                    SetAction("Compacting context", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                    phase = SessionPhase.Compacting;
                    break;
                case "session_meta":
                    ApplySessionMeta(json, ref sessionId, ref cwd, ref title);
                    lastEvent = "session_meta";
                    break;
                case "turn_context":
                    ApplyTurnContext(json, ref cwd);
                    lastEvent = "turn_context";
                    break;
                case "event_msg":
                    ApplyEventMessage(
                        json,
                        timestamp,
                        ref title,
                        ref preview,
                        ref currentAction,
                        ref currentToolName,
                        ref currentActionUpdatedAt,
                        ref lastEvent,
                        ref phase);
                    break;
                case "response_item":
                    ApplyResponseItem(
                        json,
                        timestamp,
                        ref preview,
                        ref currentAction,
                        ref currentToolName,
                        ref currentActionUpdatedAt,
                        ref lastEvent,
                        ref lastToolName,
                        ref phase);
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        var fileCreatedAt = new DateTimeOffset(File.GetCreationTimeUtc(path), TimeSpan.Zero);
        var fileLastWriteAt = new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
        var effectiveLastActivity = lastActivity ?? fileLastWriteAt;
        var location = CreateRolloutLocation(cwd, path, effectiveLastActivity);

        return new CodexRolloutSnapshot(
            ExternalSessionId: sessionId,
            Cwd: cwd,
            Title: title,
            Preview: preview,
            CurrentAction: currentAction,
            CurrentToolName: currentToolName,
            CurrentActionUpdatedAt: currentActionUpdatedAt,
            LastEvent: lastEvent,
            LastToolName: lastToolName,
            Phase: phase,
            SourcePath: path,
            Location: location,
            CandidateLocations: location is null ? [] : [location],
            CreatedAt: createdAt ?? fileCreatedAt,
            LastActivity: effectiveLastActivity);
    }

    private static void ApplySessionMeta(
        JsonElement json,
        ref string? sessionId,
        ref string? cwd,
        ref string? title)
    {
        if (JsonElementReader.FindObject(json, "payload") is not { } payload)
        {
            return;
        }

        sessionId = JsonElementReader.FindString(payload, "id") ?? sessionId;
        cwd = JsonElementReader.FindString(payload, "cwd") ?? cwd;
        title = JsonElementReader.FindString(payload, "title") ?? title;
    }

    private static void ApplyTurnContext(JsonElement json, ref string? cwd)
    {
        if (JsonElementReader.FindObject(json, "payload") is { } payload)
        {
            cwd = JsonElementReader.FindString(payload, "cwd") ?? cwd;
        }
    }

    private static void ApplyEventMessage(
        JsonElement json,
        DateTimeOffset timestamp,
        ref string? title,
        ref string? preview,
        ref string? currentAction,
        ref string? currentToolName,
        ref DateTimeOffset? currentActionUpdatedAt,
        ref string? lastEvent,
        ref SessionPhase phase)
    {
        if (JsonElementReader.FindObject(json, "payload") is not { } payload)
        {
            return;
        }

        var eventType = JsonElementReader.FindString(payload, "type");
        lastEvent = eventType ?? "event_msg";
        switch (eventType)
        {
            case "user_message":
                preview = NormalizeMessage(payload, "message") ?? preview;
                SetAction("Thinking", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                phase = SessionPhase.Processing;
                break;
            case "agent_message":
                preview = NormalizeMessage(payload, "message") ?? preview;
                SetAction("Responding", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                break;
            case "thread_name_updated":
                title = JsonElementReader.FirstString(
                    NormalizeMessage(payload, "thread_name"),
                    NormalizeMessage(payload, "name"),
                    NormalizeMessage(payload, "title")) ?? title;
                break;
            case "task_started":
                SetAction("Working", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                phase = SessionPhase.Processing;
                break;
            case "task_complete":
            case "item_completed":
                SetAction("Completed", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                phase = SessionPhase.WaitingForInput;
                break;
            case "turn_aborted":
            case "thread_rolled_back":
                SetAction("Interrupted", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                phase = SessionPhase.WaitingForInput;
                break;
            case "context_compacted":
                SetAction("Compacting context", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                phase = SessionPhase.Compacting;
                break;
            case "error":
                SetAction("Error", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                phase = SessionPhase.WaitingForInput;
                break;
            case "exec_command_end":
                SetAction("Finished command", "shell_command", timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                break;
            case "patch_apply_end":
                SetAction("Applied patch", "apply_patch", timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                break;
            case "web_search_end":
                SetAction("Finished web search", "web_search", timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                break;
        }
    }

    private static void ApplyResponseItem(
        JsonElement json,
        DateTimeOffset timestamp,
        ref string? preview,
        ref string? currentAction,
        ref string? currentToolName,
        ref DateTimeOffset? currentActionUpdatedAt,
        ref string? lastEvent,
        ref string? lastToolName,
        ref SessionPhase phase)
    {
        if (JsonElementReader.FindObject(json, "payload") is not { } payload)
        {
            return;
        }

        var itemType = JsonElementReader.FindString(payload, "type");
        lastEvent = itemType ?? "response_item";
        switch (itemType)
        {
            case "function_call":
            case "custom_tool_call":
                lastToolName = JsonElementReader.FindString(payload, "name") ?? lastToolName;
                SetAction(
                    $"Running {lastToolName ?? "tool"}",
                    lastToolName,
                    timestamp,
                    ref currentAction,
                    ref currentToolName,
                    ref currentActionUpdatedAt);
                phase = SessionPhase.Processing;
                break;
            case "function_call_output":
            case "custom_tool_call_output":
                SetAction(
                    $"Finished {lastToolName ?? "tool"}",
                    lastToolName,
                    timestamp,
                    ref currentAction,
                    ref currentToolName,
                    ref currentActionUpdatedAt);
                phase = SessionPhase.Processing;
                break;
            case "web_search_call":
                SetAction("Searching web", "web_search", timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                phase = SessionPhase.Processing;
                break;
            case "message":
                preview = NormalizeMessage(payload, "content") ?? preview;
                SetAction("Responding", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                break;
            case "reasoning":
                SetAction("Reasoning", null, timestamp, ref currentAction, ref currentToolName, ref currentActionUpdatedAt);
                break;
        }
    }

    private static string? ResolveSessionIdFromFileName(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (!name.StartsWith("rollout-", StringComparison.OrdinalIgnoreCase))
        {
            return name;
        }

        var lastDash = name.LastIndexOf('-');
        return lastDash >= 0 && lastDash + 1 < name.Length ? name[(lastDash + 1)..] : name;
    }

    private static bool TryParse(string line, out JsonElement json)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            json = document.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            json = default;
            return false;
        }
    }

    private static IEnumerable<string> ReadSharedLines(string path)
    {
        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }

    private static string? NormalizeMessage(JsonElement payload, string propertyName)
    {
        var value = JsonElementReader.FindString(payload, propertyName);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        value = value.ReplaceLineEndings(" ").Trim();
        return value.Length > 240 ? value[..240] : value;
    }

    private static void SetAction(
        string action,
        string? toolName,
        DateTimeOffset timestamp,
        ref string? currentAction,
        ref string? currentToolName,
        ref DateTimeOffset? currentActionUpdatedAt)
    {
        if (currentActionUpdatedAt is not null && currentActionUpdatedAt > timestamp)
        {
            return;
        }

        currentAction = action;
        currentToolName = toolName ?? currentToolName;
        currentActionUpdatedAt = timestamp;
    }

    private static SessionLocation? CreateRolloutLocation(string? cwd, string sourcePath, DateTimeOffset observedAt)
    {
        if (string.IsNullOrWhiteSpace(cwd) && string.IsNullOrWhiteSpace(sourcePath))
        {
            return null;
        }

        return new SessionLocation(
            Kind: SessionLocationKind.Unknown,
            ProcessId: null,
            WindowHandle: null,
            ProcessName: null,
            ExecutablePath: null,
            WindowTitle: null,
            WorkingDirectory: cwd,
            AppUserModelId: null,
            TerminalProfile: null,
            TerminalSessionId: null,
            Confidence: string.IsNullOrWhiteSpace(cwd)
                ? SessionLocationConfidence.Unknown
                : SessionLocationConfidence.Low,
            Reason: "Derived from Codex rollout metadata.",
            ObservedAt: observedAt);
    }
}
