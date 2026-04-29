using System.Text.Json;
using System.Text;
using Microsoft.Extensions.Logging;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Monitor.Transcripts;

internal sealed class SessionTranscriptReader(ILogger<SessionTranscriptReader> logger)
{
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
        if (observedAt <= source.LastObservedActivity)
        {
            return null;
        }

        var lastLine = ReadLastNonEmptyLine(source.Path);
        if (string.IsNullOrWhiteSpace(lastLine))
        {
            return null;
        }

        return new SessionTranscriptObservation(
            source.Key,
            source.Path,
            Title: null,
            Preview: ExtractPreview(lastLine),
            ObservedAt: observedAt);
    }

    private string? ReadLastNonEmptyLine(string path)
    {
        try
        {
            string? candidate = null;
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length == 0)
            {
                return null;
            }

            var byteCount = (int)Math.Min(stream.Length, MaxTailBytes);
            var buffer = new byte[byteCount];
            stream.Seek(-byteCount, SeekOrigin.End);
            stream.ReadExactly(buffer);

            var text = Encoding.UTF8.GetString(buffer);
            foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Reverse())
            {
                if (!string.IsNullOrWhiteSpace(line) && !line.StartsWith('\uFFFD'))
                {
                    candidate = line;
                    break;
                }
            }

            return candidate;
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Transcript is temporarily unavailable: {Path}", path);
            return null;
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogDebug(ex, "Transcript cannot be read: {Path}", path);
            return null;
        }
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

    private static string? TrimPreview(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.ReplaceLineEndings(" ").Trim();
        return normalized.Length <= 160
            ? normalized
            : string.Concat(normalized.AsSpan(0, 157), "...");
    }
}
