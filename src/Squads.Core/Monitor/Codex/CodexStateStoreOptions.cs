namespace Squads.Core.Monitor.Codex;

internal sealed record CodexStateStoreOptions(
    string StateDatabasePath,
    TimeSpan PollInterval,
    int MaxThreads)
{
    public static CodexStateStoreOptions FromEnvironment()
    {
        var defaultPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".codex",
            "state_5.sqlite");

        return new CodexStateStoreOptions(
            StateDatabasePath: Environment.GetEnvironmentVariable("SQUADS_CODEX_STATE_DB") ?? defaultPath,
            PollInterval: ReadTimeSpan("SQUADS_CODEX_STATE_POLL_MS", TimeSpan.FromSeconds(2)),
            MaxThreads: ReadPositiveInt("SQUADS_CODEX_STATE_MAX_THREADS", 16));
    }

    private static TimeSpan ReadTimeSpan(string variableName, TimeSpan fallback)
    {
        var raw = Environment.GetEnvironmentVariable(variableName);
        return int.TryParse(raw, out var milliseconds) && milliseconds > 0
            ? TimeSpan.FromMilliseconds(milliseconds)
            : fallback;
    }

    private static int ReadPositiveInt(string variableName, int fallback)
    {
        var raw = Environment.GetEnvironmentVariable(variableName);
        return int.TryParse(raw, out var value) && value > 0
            ? value
            : fallback;
    }
}
