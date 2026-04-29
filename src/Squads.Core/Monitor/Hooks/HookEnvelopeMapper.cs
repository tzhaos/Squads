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

        return new HookEnvelope(
            Provider: JsonElementReader.FindString(body, "provider") ?? "codex",
            EventType: eventType,
            ExternalSessionId: sessionId,
            Cwd: cwd,
            ToolName: toolName,
            Source: JsonElementReader.FindString(body, "source"),
            ReceivedAt: DateTimeOffset.UtcNow);
    }
}
