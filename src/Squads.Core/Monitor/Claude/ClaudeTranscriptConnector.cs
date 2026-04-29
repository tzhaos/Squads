using Microsoft.Extensions.Logging;
using Squads.Core.Agents;
using Squads.Core.Contracts;
using Squads.Core.Locations;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Transcripts;

namespace Squads.Core.Monitor.Claude;

internal sealed class ClaudeTranscriptConnector(
    SessionVisibilityOptions options,
    SessionTranscriptReader reader,
    IAgentEventSink sink,
    ILogger<ClaudeTranscriptConnector> logger) : IAgentConnector
{
    private readonly IWindowsProcessSnapshotProvider processSnapshots = new WindowsProcessSnapshotProvider();
    private CancellationTokenSource? stopTokenSource;
    private Task? loop;

    public string ConnectorId => "claude.transcript";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        stopTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        loop = Task.Run(() => RunAsync(stopTokenSource.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (stopTokenSource is null || loop is null)
        {
            return;
        }

        await stopTokenSource.CancelAsync();
        await loop.WaitAsync(cancellationToken);
        stopTokenSource.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(options.TranscriptPollInterval);

        Refresh();
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var sources = RecentTranscriptSources().ToArray();
        if (sources.Length == 0)
        {
            return;
        }

        var processHint = sources.Length == 1
            ? SingleClaudeProcessHint()
            : null;
        var imported = 0;
        foreach (var source in sources)
        {
            var observation = reader.ReadIfChanged(source.Transcript);
            if (observation is null)
            {
                continue;
            }

            sink.Publish(new AgentSessionEvent(
                Key: observation.Key,
                AgentId: AgentIds.Claude,
                ExternalSessionId: observation.Key.ExternalSessionId,
                Provider: AgentIds.Claude,
                Kind: AgentSessionEventKind.Transcript,
                Source: new AgentSessionEventSource(ConnectorId, observation.Path),
                Phase: SessionPhase.Idle,
                Cwd: source.WorkingDirectory,
                Title: observation.Title ?? HookTitle(source.WorkingDirectory),
                Preview: observation.Preview,
                CurrentAction: "Waiting for input",
                CurrentToolName: null,
                CurrentActionUpdatedAt: observation.ObservedAt,
                LastEvent: "transcript.discovered",
                LastToolName: null,
                SourcePath: observation.Path,
                Location: null,
                CandidateLocations: [],
                LocationHint: processHint is null && string.IsNullOrWhiteSpace(source.WorkingDirectory)
                    ? null
                    : new SessionLocationHint(
                        WorkingDirectory: source.WorkingDirectory,
                        Process: processHint,
                        Terminal: null,
                        SourceApp: processHint is null ? null : AgentIds.Claude,
                        ObservedAt: observation.ObservedAt),
                CreatedAt: null,
                ObservedAt: observation.ObservedAt));
            imported++;
        }

        if (imported > 0)
        {
            logger.LogDebug("Imported {Count} Claude transcript sessions", imported);
        }
    }

    private IEnumerable<ClaudeTranscriptSource> RecentTranscriptSources()
    {
        var projectsDirectory = ClaudeProjectsDirectory();
        if (projectsDirectory is null || !Directory.Exists(projectsDirectory))
        {
            yield break;
        }

        var cutoff = DateTimeOffset.UtcNow - options.VisibleIdleWindow;
        string[] files;
        try
        {
            files = Directory.EnumerateFiles(projectsDirectory, "*.jsonl", SearchOption.AllDirectories).ToArray();
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Claude projects directory is temporarily unavailable: {Path}", projectsDirectory);
            yield break;
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogDebug(ex, "Claude projects directory cannot be read: {Path}", projectsDirectory);
            yield break;
        }

        foreach (var path in files)
        {
            if (!IsTopLevelSessionTranscript(projectsDirectory, path)
                || LastWriteTime(path) is not { } updatedAt
                || updatedAt < cutoff)
            {
                continue;
            }

            var sessionId = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                continue;
            }

            var projectDirectory = Directory.GetParent(path)?.Name;
            yield return new ClaudeTranscriptSource(
                new SessionTranscriptSource(
                    new SessionKey(AgentIds.Claude, sessionId),
                    path,
                    updatedAt),
                DecodeProjectDirectory(projectDirectory),
                updatedAt);
        }
    }

    private HookProcessInfo? SingleClaudeProcessHint()
    {
        var processes = processSnapshots
            .GetProcesses()
            .Where(IsClaudeProcess)
            .ToArray();
        if (processes.Length != 1)
        {
            return null;
        }

        var process = processes[0];
        return new HookProcessInfo(
            Pid: process.ProcessId,
            ParentPid: process.ParentProcessId,
            ProcessName: process.ProcessName,
            ExecutablePath: process.ExecutablePath,
            Arguments: []);
    }

    private static bool IsTopLevelSessionTranscript(string projectsDirectory, string path)
    {
        var relativePath = Path.GetRelativePath(projectsDirectory, path);
        if (relativePath.Contains($"{Path.DirectorySeparatorChar}subagents{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
            || relativePath.Contains($"{Path.AltDirectorySeparatorChar}subagents{Path.AltDirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return relativePath.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]).Length == 2;
    }

    private static DateTimeOffset? LastWriteTime(string path)
    {
        try
        {
            var updatedAt = File.GetLastWriteTimeUtc(path);
            return updatedAt == DateTime.MinValue
                ? null
                : new DateTimeOffset(updatedAt, TimeSpan.Zero);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? ClaudeProjectsDirectory()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return string.IsNullOrWhiteSpace(home)
            ? null
            : Path.Combine(home, ".claude", "projects");
    }

    private static string? DecodeProjectDirectory(string? projectDirectory)
    {
        if (string.IsNullOrWhiteSpace(projectDirectory) || projectDirectory.Length < 4)
        {
            return null;
        }

        if (projectDirectory[1..3] != "--" || !char.IsAsciiLetter(projectDirectory[0]))
        {
            return null;
        }

        var driveRoot = $"{char.ToUpperInvariant(projectDirectory[0])}:{Path.DirectorySeparatorChar}";
        var encodedPath = projectDirectory[3..];
        return ExistingDecodedPath(driveRoot, encodedPath)
            ?? $"{driveRoot}{encodedPath.Replace('-', Path.DirectorySeparatorChar)}";
    }

    private static string? ExistingDecodedPath(string driveRoot, string encodedPath)
    {
        var hyphenIndexes = encodedPath
            .Select((ch, index) => (ch, index))
            .Where(item => item.ch == '-')
            .Select(item => item.index)
            .ToArray();
        if (hyphenIndexes.Length > 16)
        {
            return null;
        }

        return DecodedPathCandidates(driveRoot, encodedPath, hyphenIndexes)
            .Where(Directory.Exists)
            .OrderBy(path => path.Count(ch => ch == Path.DirectorySeparatorChar || ch == Path.AltDirectorySeparatorChar))
            .FirstOrDefault();
    }

    private static IEnumerable<string> DecodedPathCandidates(
        string driveRoot,
        string encodedPath,
        IReadOnlyList<int> hyphenIndexes)
    {
        var combinations = 1 << hyphenIndexes.Count;
        for (var mask = 0; mask < combinations; mask++)
        {
            var chars = encodedPath.ToCharArray();
            for (var bit = 0; bit < hyphenIndexes.Count; bit++)
            {
                if ((mask & (1 << bit)) != 0)
                {
                    chars[hyphenIndexes[bit]] = Path.DirectorySeparatorChar;
                }
            }

            yield return string.Concat(driveRoot, new string(chars));
        }
    }

    private static bool IsClaudeProcess(WindowsProcessSnapshot process)
    {
        return NameContains(process, "claude");
    }

    private static bool NameContains(WindowsProcessSnapshot process, string value)
    {
        return (process.ProcessName?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false)
            || (process.ExecutablePath?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private static string? HookTitle(string? cwd)
    {
        if (string.IsNullOrWhiteSpace(cwd))
        {
            return AgentIds.Claude;
        }

        var projectName = Path.GetFileName(cwd.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar));
        return string.IsNullOrWhiteSpace(projectName)
            ? AgentIds.Claude
            : $"{AgentIds.Claude}: {projectName}";
    }

    private sealed record ClaudeTranscriptSource(
        SessionTranscriptSource Transcript,
        string? WorkingDirectory,
        DateTimeOffset UpdatedAt);
}
