using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Squads.Core.Monitor.Codex;

internal sealed class SqliteCodexThreadStateSource(
    CodexStateStoreOptions options,
    ILogger<SqliteCodexThreadStateSource> logger) : ICodexThreadStateSource
{
    public IReadOnlyList<CodexThreadState> ReadRecentThreads(
        DateTimeOffset now,
        TimeSpan importWindow,
        int maxThreads)
    {
        if (!File.Exists(options.StateDatabasePath))
        {
            return [];
        }

        try
        {
            return ReadThreads(now, importWindow, maxThreads);
        }
        catch (SqliteException ex)
        {
            logger.LogDebug(ex, "Codex state store is not readable yet: {Path}", options.StateDatabasePath);
            return [];
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Codex state store is temporarily unavailable: {Path}", options.StateDatabasePath);
            return [];
        }
    }

    private IReadOnlyList<CodexThreadState> ReadThreads(
        DateTimeOffset now,
        TimeSpan importWindow,
        int maxThreads)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = options.StateDatabasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Shared
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, title, cwd, source, rollout_path, created_at, updated_at, created_at_ms, updated_at_ms
            FROM threads
            WHERE archived = 0
              AND COALESCE(updated_at_ms, updated_at * 1000) >= $minUpdatedAtMs
            ORDER BY COALESCE(updated_at_ms, updated_at * 1000) DESC
            LIMIT $limit
            """;
        command.Parameters.AddWithValue("$minUpdatedAtMs", now.Subtract(importWindow).ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$limit", maxThreads);

        using var reader = command.ExecuteReader();
        var threads = new List<CodexThreadState>();
        while (reader.Read())
        {
            var threadId = reader.GetString(0);
            if (string.IsNullOrWhiteSpace(threadId))
            {
                continue;
            }

            threads.Add(new CodexThreadState(
                ThreadId: threadId,
                Title: ReadString(reader, 1),
                WorkingDirectory: NormalizePath(ReadString(reader, 2)),
                Source: ReadString(reader, 3),
                TranscriptPath: NormalizePath(ReadString(reader, 4)),
                CreatedAt: ReadTimestamp(reader, secondsOrdinal: 5, millisecondsOrdinal: 7),
                UpdatedAt: ReadTimestamp(reader, secondsOrdinal: 6, millisecondsOrdinal: 8)));
        }

        return threads;
    }

    private static DateTimeOffset ReadTimestamp(
        SqliteDataReader reader,
        int secondsOrdinal,
        int millisecondsOrdinal)
    {
        if (!reader.IsDBNull(millisecondsOrdinal))
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(millisecondsOrdinal));
        }

        return DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(secondsOrdinal));
    }

    private static string? ReadString(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        var value = reader.GetString(ordinal);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? NormalizePath(string? value)
    {
        const string extendedPathPrefix = @"\\?\";
        return value?.StartsWith(extendedPathPrefix, StringComparison.Ordinal) == true
            ? value[extendedPathPrefix.Length..]
            : value;
    }
}
