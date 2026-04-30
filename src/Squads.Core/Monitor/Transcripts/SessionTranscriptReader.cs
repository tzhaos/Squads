using System.Collections.Concurrent;
using System.Text.Json;
using System.Text;
using Microsoft.Extensions.Logging;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Monitor.Transcripts;

internal sealed class SessionTranscriptReader(ILogger<SessionTranscriptReader> logger)
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> observedFiles = new();
    private const int MaxHeadBytes = 256 * 1024;
    private const int MaxTailBytes = 256 * 1024;

    public SessionTranscriptObservation? ReadIfChanged(SessionTranscriptSource source)
    {
        if (!File.Exists(source.Path))
        {
            return null;
        }

        var updatedAt = File.GetLastWriteTimeUtc(source.Path);
        if (updatedAt == DateTime.MinValue)
        {
            return null;
        }

        var observedAt = new DateTimeOffset(updatedAt, TimeSpan.Zero);
        if (observedFiles.TryGetValue(source.Path, out var lastObserved)
            && observedAt <= lastObserved)
        {
            return null;
        }

        var lines = ReadTranscriptLines(source.Path);
        if (lines.Count == 0)
        {
            return null;
        }

        var activity = InferActivity(lines, observedAt);
        observedFiles[source.Path] = observedAt;
        return new SessionTranscriptObservation(
            source.Key,
            source.Path,
            Title: ExtractTitle(lines),
            Preview: ExtractPreview(lines[^1]),
            Phase: activity.Phase,
            CurrentAction: activity.CurrentAction,
            CurrentActionUpdatedAt: activity.UpdatedAt,
            ObservedAt: observedAt);
    }

    private IReadOnlyList<string> ReadTranscriptLines(string path)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length == 0)
            {
                return [];
            }

            var text = ReadTranscriptSample(stream);
            return text
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith('\uFFFD'))
                .ToArray();
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Transcript is temporarily unavailable: {Path}", path);
            return [];
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogDebug(ex, "Transcript cannot be read: {Path}", path);
            return [];
        }
    }

    private static string ReadTranscriptSample(FileStream stream)
    {
        if (stream.Length <= MaxHeadBytes + MaxTailBytes)
        {
            var buffer = new byte[stream.Length];
            stream.ReadExactly(buffer);
            return Encoding.UTF8.GetString(buffer);
        }

        var head = new byte[MaxHeadBytes];
        stream.ReadExactly(head);

        var tail = new byte[MaxTailBytes];
        stream.Seek(-MaxTailBytes, SeekOrigin.End);
        stream.ReadExactly(tail);

        return string.Concat(
            Encoding.UTF8.GetString(head),
            "\n",
            Encoding.UTF8.GetString(tail));
    }

    private static string? ExtractTitle(IReadOnlyList<string> lines)
    {
        string? aiTitle = null;
        string? summary = null;
        string? firstUserMessage = null;

        foreach (var line in lines)
        {
            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                var type = JsonElementReader.FindString(root, "type");
                if (string.Equals(type, "ai-title", StringComparison.OrdinalIgnoreCase))
                {
                    aiTitle = TrimTitle(JsonElementReader.FindString(root, "aiTitle"));
                }
                else if (summary is null
                    && string.Equals(type, "summary", StringComparison.OrdinalIgnoreCase))
                {
                    summary = TrimTitle(JsonElementReader.FindString(root, "summary"));
                }
                else if (firstUserMessage is null
                    && string.Equals(type, "user", StringComparison.OrdinalIgnoreCase)
                    && !FindBool(root, "isMeta")
                    && JsonElementReader.TryGetProperty(root, "message", out var message))
                {
                    firstUserMessage = TrimTitle(FirstText(message));
                }
            }
            catch (JsonException)
            {
            }
        }

        return aiTitle ?? summary ?? firstUserMessage;
    }

    private static string? ExtractPreview(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            return FirstText(document.RootElement);
        }
        catch (JsonException)
        {
            return TrimPreview(line);
        }
    }

    private static string? FirstText(JsonElement element)
    {
        var direct = JsonElementReader.FirstString(
            JsonElementReader.FindString(element, "summary"),
            JsonElementReader.FindString(element, "text"),
            JsonElementReader.FindString(element, "content"));
        if (!string.IsNullOrWhiteSpace(direct))
        {
            return TrimPreview(direct);
        }

        if (JsonElementReader.TryGetProperty(element, "message", out var message)
            && FirstText(message) is { } messageText)
        {
            return messageText;
        }

        if (JsonElementReader.TryGetProperty(element, "content", out var content)
            && content.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in content.EnumerateArray())
            {
                if (FirstText(item) is { } itemText)
                {
                    return itemText;
                }
            }
        }

        return null;
    }

    private static TranscriptActivity InferActivity(
        IReadOnlyList<string> lines,
        DateTimeOffset observedAt)
    {
        foreach (var line in lines.Reverse())
        {
            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                var timestamp = JsonElementReader.FindDateTimeOffset(root, "timestamp") ?? observedAt;
                var type = JsonElementReader.FindString(root, "type");
                var payload = JsonElementReader.FindObject(root, "payload");
                var payloadType = JsonElementReader.FindString(payload, "type");

                if (string.Equals(type, "response_item", StringComparison.OrdinalIgnoreCase))
                {
                    var phase = JsonElementReader.FindString(payload, "phase");
                    if (string.Equals(payloadType, "message", StringComparison.OrdinalIgnoreCase))
                    {
                        return string.Equals(phase, "final", StringComparison.OrdinalIgnoreCase)
                            ? new TranscriptActivity(SessionPhase.Ended, "Done", timestamp)
                            : new TranscriptActivity(SessionPhase.Processing, "Responding", timestamp);
                    }

                    if (string.Equals(payloadType, "function_call", StringComparison.OrdinalIgnoreCase))
                    {
                        var name = JsonElementReader.FindString(payload, "name");
                        return new TranscriptActivity(
                            SessionPhase.Processing,
                            string.IsNullOrWhiteSpace(name) ? "Running tool" : $"Running {name}",
                            timestamp);
                    }

                    if (string.Equals(payloadType, "reasoning", StringComparison.OrdinalIgnoreCase))
                    {
                        return new TranscriptActivity(SessionPhase.Processing, "Thinking", timestamp);
                    }
                }

                if (string.Equals(type, "event_msg", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(payloadType, "agent_message", StringComparison.OrdinalIgnoreCase))
                    {
                        var phase = JsonElementReader.FindString(payload, "phase");
                        return string.Equals(phase, "final", StringComparison.OrdinalIgnoreCase)
                            ? new TranscriptActivity(SessionPhase.Ended, "Done", timestamp)
                            : new TranscriptActivity(SessionPhase.Processing, "Responding", timestamp);
                    }

                    if (string.Equals(payloadType, "task_started", StringComparison.OrdinalIgnoreCase))
                    {
                        return new TranscriptActivity(SessionPhase.Processing, "Thinking", timestamp);
                    }

                    if (string.Equals(payloadType, "exec_command_begin", StringComparison.OrdinalIgnoreCase))
                    {
                        return new TranscriptActivity(SessionPhase.Processing, "Running command", timestamp);
                    }

                    if (string.Equals(payloadType, "exec_command_end", StringComparison.OrdinalIgnoreCase))
                    {
                        return new TranscriptActivity(SessionPhase.Processing, "Reading command output", timestamp);
                    }

                    if (string.Equals(payloadType, "token_count", StringComparison.OrdinalIgnoreCase))
                    {
                        return new TranscriptActivity(SessionPhase.Processing, "Thinking", timestamp);
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        return new TranscriptActivity(null, null, null);
    }

    private static bool FindBool(JsonElement element, string name)
    {
        return JsonElementReader.TryGetProperty(element, name, out var value)
            && value.ValueKind == JsonValueKind.True;
    }

    private static string? TrimTitle(string? value)
    {
        return TrimText(value, maxLength: 120);
    }

    private static string? TrimPreview(string? value)
    {
        return TrimText(value, maxLength: 160);
    }

    private static string? TrimText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.ReplaceLineEndings(" ").Trim();
        return normalized.Length <= maxLength
            ? normalized
            : string.Concat(normalized.AsSpan(0, maxLength - 3), "...");
    }

    private sealed record TranscriptActivity(
        SessionPhase? Phase,
        string? CurrentAction,
        DateTimeOffset? UpdatedAt);
}
