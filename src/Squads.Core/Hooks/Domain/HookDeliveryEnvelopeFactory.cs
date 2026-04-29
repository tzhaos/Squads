using System.Reflection;
using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Hooks.Domain;

internal static class HookDeliveryEnvelopeFactory
{
    public static HookDeliveryEnvelope Create(
        string stdin,
        string provider,
        string source,
        HookProcessInfo process,
        HookTerminalInfo terminal)
    {
        var payload = TryParseJson(stdin);
        var metadata = HookMetadataExtractor.Extract(payload);
        var cwd = JsonElementReader.FirstString(
            HookMetadataExtractor.FindString(payload, "cwd"),
            HookMetadataExtractor.FindString(payload, "currentDirectory"),
            Environment.CurrentDirectory);

        var eventType = JsonElementReader.FirstString(
            HookMetadataExtractor.FindString(payload, "hook_event_name"),
            HookMetadataExtractor.FindString(payload, "eventType"),
            HookMetadataExtractor.FindString(payload, "event_type"),
            HookMetadataExtractor.FindString(payload, "type"));

        var sessionId = JsonElementReader.FirstString(
            HookMetadataExtractor.FindString(payload, "session_id"),
            HookMetadataExtractor.FindString(payload, "thread_id"),
            HookMetadataExtractor.FindString(payload, "threadId"),
            HookMetadataExtractor.FindString(payload, "conversationId"),
            HookMetadataExtractor.FindString(payload, "sessionKey"),
            HookMetadataExtractor.FindString(payload, "transcript_path"),
            HookMetadataExtractor.FindString(payload, "transcriptPath"),
            metadata.GetValueOrDefault("session_id"),
            metadata.GetValueOrDefault("thread_id"),
            metadata.GetValueOrDefault("threadId"),
            metadata.GetValueOrDefault("transcript_path"));

        metadata["hook_forwarder_version"] = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";
        metadata["managed_by"] = "squads";

        return new HookDeliveryEnvelope(
            Id: Guid.NewGuid(),
            Provider: provider,
            Source: source,
            EventType: eventType,
            SessionId: sessionId,
            Cwd: cwd,
            Process: process,
            Terminal: terminal,
            Metadata: metadata,
            Payload: payload,
            RawStdin: payload is null ? NullIfEmpty(stdin) : null,
            SentAt: DateTimeOffset.UtcNow);
    }

    private static JsonElement? TryParseJson(string stdin)
    {
        var normalized = stdin.TrimStart('\uFEFF', '\u200B', '\r', '\n', '\t', ' ');
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(normalized);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? NullIfEmpty(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
