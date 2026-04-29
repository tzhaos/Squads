using System.Text.Json;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Hooks.Domain;

internal static class HookMetadataExtractor
{
    public static Dictionary<string, string> Extract(JsonElement? payload)
    {
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (payload is null)
        {
            return metadata;
        }

        if (JsonElementReader.TryGetProperty(payload.Value, "metadata", out var metadataElement)
            && metadataElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in metadataElement.EnumerateObject())
            {
                var value = JsonElementReader.ToStringValue(property.Value);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    metadata[property.Name] = value;
                }
            }
        }

        Capture(metadata, payload.Value, "tool_name");
        Capture(metadata, payload.Value, "tool_use_id");
        Capture(metadata, payload.Value, "cwd");
        Capture(metadata, payload.Value, "session_id");
        Capture(metadata, payload.Value, "thread_id");
        Capture(metadata, payload.Value, "threadId");
        Capture(metadata, payload.Value, "hook_event_name");
        Capture(metadata, payload.Value, "transcript_path");
        Capture(metadata, payload.Value, "transcriptPath");
        Capture(metadata, payload.Value, "permissionDecision");
        Capture(metadata, payload.Value, "notification_type");

        return metadata;
    }

    public static string? FindString(JsonElement? payload, string propertyName)
    {
        if (payload is null)
        {
            return null;
        }

        if (JsonElementReader.TryGetProperty(payload.Value, propertyName, out var value))
        {
            return JsonElementReader.ToStringValue(value);
        }

        if (JsonElementReader.TryGetProperty(payload.Value, "metadata", out var metadata)
            && metadata.ValueKind == JsonValueKind.Object
            && JsonElementReader.TryGetProperty(metadata, propertyName, out var metadataValue))
        {
            return JsonElementReader.ToStringValue(metadataValue);
        }

        return null;
    }

    private static void Capture(Dictionary<string, string> metadata, JsonElement payload, string propertyName)
    {
        var value = FindString(payload, propertyName);
        if (!string.IsNullOrWhiteSpace(value))
        {
            metadata[propertyName] = value;
        }
    }
}
