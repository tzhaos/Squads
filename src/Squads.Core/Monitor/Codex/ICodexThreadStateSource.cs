namespace Squads.Core.Monitor.Codex;

internal interface ICodexThreadStateSource
{
    IReadOnlyList<CodexThreadState> ReadRecentThreads(
        DateTimeOffset now,
        TimeSpan importWindow,
        int maxThreads);
}
