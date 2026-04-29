namespace Squads.Core.Monitor.Claude;

internal sealed record ClaudeSessionMonitorOptions(
    string SessionsDirectory,
    string ProjectsDirectory,
    TimeSpan PollInterval)
{
    public static ClaudeSessionMonitorOptions FromEnvironment()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var claudeHome = Path.Combine(home, ".claude");
        return new ClaudeSessionMonitorOptions(
            SessionsDirectory: Environment.GetEnvironmentVariable("SQUADS_CLAUDE_SESSIONS_DIR")
                ?? Path.Combine(claudeHome, "sessions"),
            ProjectsDirectory: Environment.GetEnvironmentVariable("SQUADS_CLAUDE_PROJECTS_DIR")
                ?? Path.Combine(claudeHome, "projects"),
            PollInterval: ReadTimeSpan("SQUADS_CLAUDE_SESSION_POLL_MS", TimeSpan.FromSeconds(2)));
    }

    private static TimeSpan ReadTimeSpan(string variableName, TimeSpan fallback)
    {
        var raw = Environment.GetEnvironmentVariable(variableName);
        return int.TryParse(raw, out var milliseconds) && milliseconds > 0
            ? TimeSpan.FromMilliseconds(milliseconds)
            : fallback;
    }
}
