using System.Text.Json;
using Microsoft.Extensions.Logging;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Monitor.Claude;

internal sealed class FileSystemClaudeSessionStateSource(
    ClaudeSessionMonitorOptions options,
    ILogger<FileSystemClaudeSessionStateSource> logger) : IClaudeSessionStateSource
{
    public IReadOnlyList<ClaudeSessionState> ReadSessions()
    {
        if (!Directory.Exists(options.SessionsDirectory))
        {
            return [];
        }

        return Directory
            .EnumerateFiles(options.SessionsDirectory, "*.json", SearchOption.TopDirectoryOnly)
            .Select(ReadSession)
            .Where(session => session is not null)
            .Cast<ClaudeSessionState>()
            .ToArray();
    }

    private ClaudeSessionState? ReadSession(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            var sessionId = JsonElementReader.FindString(root, "sessionId");
            var processId = FindInt(root, "pid");
            if (string.IsNullOrWhiteSpace(sessionId) || processId is not > 0)
            {
                return null;
            }

            return new ClaudeSessionState(
                SessionId: sessionId,
                ProcessId: processId.Value,
                WorkingDirectory: JsonElementReader.FindString(root, "cwd"),
                Kind: JsonElementReader.FindString(root, "kind"),
                Entrypoint: JsonElementReader.FindString(root, "entrypoint"),
                StartedAt: ReadStartedAt(root),
                SessionFilePath: path,
                TranscriptPath: FindTranscriptPath(sessionId));
        }
        catch (JsonException ex)
        {
            logger.LogDebug(ex, "Claude session file is not readable JSON: {Path}", path);
            return null;
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Claude session file is temporarily unavailable: {Path}", path);
            return null;
        }
    }

    private string? FindTranscriptPath(string sessionId)
    {
        if (!Directory.Exists(options.ProjectsDirectory))
        {
            return null;
        }

        return Directory
            .EnumerateFiles(options.ProjectsDirectory, $"{sessionId}.jsonl", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static DateTimeOffset ReadStartedAt(JsonElement root)
    {
        var startedAt = FindLong(root, "startedAt");
        return startedAt is > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(startedAt.Value)
            : DateTimeOffset.UtcNow;
    }

    private static int? FindInt(JsonElement element, string name)
    {
        if (!JsonElementReader.TryGetProperty(element, name, out var value))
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

    private static long? FindLong(JsonElement element, string name)
    {
        if (!JsonElementReader.TryGetProperty(element, name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out var parsed) => parsed,
            JsonValueKind.String when long.TryParse(value.GetString(), out var parsed) => parsed,
            _ => null
        };
    }
}
