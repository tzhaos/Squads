using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Monitor.Codex;

internal static class CodexAppServerProtocol
{
    public static CodexAppServerThread? ParseThread(JsonElement thread)
    {
        var id = JsonElementReader.FindString(thread, "id");
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var status = JsonElementReader.FindObject(thread, "status");
        return new CodexAppServerThread(
            Id: id,
            Name: Normalize(JsonElementReader.FindString(thread, "name")),
            Preview: Normalize(JsonElementReader.FindString(thread, "preview")),
            Cwd: Normalize(JsonElementReader.FindString(thread, "cwd")),
            Path: Normalize(JsonElementReader.FindString(thread, "path")),
            Source: Normalize(ReadSource(thread)),
            StatusType: status is null ? null : JsonElementReader.FindString(status, "type"),
            ActiveFlags: ReadStringArray(status, "activeFlags"),
            CreatedAt: ReadUnixTime(thread, "createdAt") ?? DateTimeOffset.UtcNow,
            UpdatedAt: ReadUnixTime(thread, "updatedAt") ?? DateTimeOffset.UtcNow);
    }

    public static IReadOnlyList<CodexAppServerThread> ParseThreadList(JsonElement result)
    {
        if (!JsonElementReader.TryGetProperty(result, "data", out var data)
            || data.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return data.EnumerateArray()
            .Select(ParseThread)
            .Where(thread => thread is not null)
            .Cast<CodexAppServerThread>()
            .ToArray();
    }

    public static SessionPhase PhaseFromStatus(string? statusType, IReadOnlyList<string> activeFlags)
    {
        if (string.Equals(statusType, "active", StringComparison.OrdinalIgnoreCase))
        {
            if (activeFlags.Contains("waitingOnApproval", StringComparer.OrdinalIgnoreCase))
            {
                return SessionPhase.WaitingForApproval;
            }

            if (activeFlags.Contains("waitingOnUserInput", StringComparer.OrdinalIgnoreCase))
            {
                return SessionPhase.WaitingForInput;
            }

            return SessionPhase.Processing;
        }

        return SessionPhase.Idle;
    }

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.ReplaceLineEndings("\n").Trim();
        return normalized.Length == 0 ? null : normalized;
    }

    private static IReadOnlyList<string> ReadStringArray(JsonElement? element, string name)
    {
        if (element is null
            || !JsonElementReader.TryGetProperty(element.Value, name, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Cast<string>()
            .ToArray();
    }

    private static string? ReadSource(JsonElement thread)
    {
        if (!JsonElementReader.TryGetProperty(thread, "source", out var source))
        {
            return null;
        }

        if (source.ValueKind == JsonValueKind.String)
        {
            return source.GetString();
        }

        if (JsonElementReader.TryGetProperty(source, "custom", out var custom)
            && custom.ValueKind == JsonValueKind.String)
        {
            return custom.GetString();
        }

        return source.GetRawText();
    }

    private static DateTimeOffset? ReadUnixTime(JsonElement element, string name)
    {
        if (!JsonElementReader.TryGetProperty(element, name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number))
        {
            return DateTimeOffset.FromUnixTimeMilliseconds((long)(number * 1000));
        }

        return null;
    }
}
