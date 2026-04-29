using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Rollouts;

internal sealed class CodexSessionsWatcher(
    ILogger<CodexSessionsWatcher> logger,
    CodexSessionsOptions options,
    SessionStore store,
    CodexRolloutParser parser) : BackgroundService
{
    private const int MaxTransientRetries = 8;
    private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);
    private readonly ConcurrentDictionary<string, PendingParse> pendingPaths = new(StringComparer.OrdinalIgnoreCase);
    private FileSystemWatcher? watcher;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Directory.CreateDirectory(options.Root);
        logger.LogInformation("Watching Codex sessions root: {Root}", options.Root);

        ScanExisting(options.Root);
        watcher = CreateWatcher(options.Root);
        watcher.EnableRaisingEvents = true;

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(250, stoppingToken);
            FlushPending();
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        watcher?.Dispose();
        watcher = null;
        return base.StopAsync(cancellationToken);
    }

    private FileSystemWatcher CreateWatcher(string root)
    {
        var fileWatcher = new FileSystemWatcher(root)
        {
            IncludeSubdirectories = true,
            Filter = "*.jsonl",
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
        };
        fileWatcher.Created += (_, args) => Queue(args.FullPath);
        fileWatcher.Changed += (_, args) => Queue(args.FullPath);
        fileWatcher.Renamed += (_, args) => Queue(args.FullPath);
        return fileWatcher;
    }

    private void ScanExisting(string root)
    {
        var candidates = Directory
            .EnumerateFiles(root, "*.jsonl", SearchOption.AllDirectories)
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ToArray();

        logger.LogInformation(
            "Startup scan found {Count} Codex rollout files",
            candidates.Length);

        var imported = 0;
        foreach (var file in candidates)
        {
            if (Parse(file.FullName))
            {
                imported++;
            }
        }

        logger.LogInformation("Startup scan imported {Count} Codex sessions", imported);
    }

    private void Queue(string path)
    {
        pendingPaths[path] = new PendingParse(Attempts: 0, NextAttemptAt: DateTimeOffset.UtcNow);
    }

    private void FlushPending()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var item in pendingPaths.ToArray())
        {
            if (item.Value.NextAttemptAt > now)
            {
                continue;
            }

            if (pendingPaths.TryRemove(item.Key, out var pending))
            {
                Parse(item.Key, pending.Attempts);
            }
        }
    }

    private bool Parse(string path, int transientAttempts = 0)
    {
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            var snapshot = parser.Parse(path);
            if (snapshot is not null)
            {
                store.ApplyRollout(snapshot);
                return true;
            }

            return false;
        }
        catch (IOException ex)
        {
            QueueRetry(path, transientAttempts, ex);
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            QueueRetry(path, transientAttempts, ex);
            return false;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to parse Codex session file {Path}", path);
            return false;
        }
    }

    private void QueueRetry(string path, int transientAttempts, Exception exception)
    {
        var nextAttempts = transientAttempts + 1;
        if (nextAttempts > MaxTransientRetries)
        {
            logger.LogWarning(
                exception,
                "Dropping Codex session file {Path} after {Attempts} transient parse attempts",
                path,
                transientAttempts);
            return;
        }

        var delay = RetryDelay(nextAttempts);
        pendingPaths[path] = new PendingParse(nextAttempts, DateTimeOffset.UtcNow + delay);
        logger.LogDebug(
            exception,
            "Retrying Codex session file {Path} in {Delay} after transient parse failure {Attempt}/{MaxAttempts}",
            path,
            delay,
            nextAttempts,
            MaxTransientRetries);
    }

    private static TimeSpan RetryDelay(int attempts)
    {
        var multiplier = Math.Pow(2, Math.Max(0, attempts - 1));
        var delay = TimeSpan.FromMilliseconds(InitialRetryDelay.TotalMilliseconds * multiplier);
        return delay <= MaxRetryDelay ? delay : MaxRetryDelay;
    }

    private sealed record PendingParse(int Attempts, DateTimeOffset NextAttemptAt);
}
