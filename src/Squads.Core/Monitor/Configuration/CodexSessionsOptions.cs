namespace Squads.Core.Monitor.Configuration;

internal sealed record CodexSessionsOptions(
    string Root,
    TimeSpan ActivePhaseWindow,
    TimeSpan VisibleIdleWindow)
{
    public static CodexSessionsOptions FromEnvironment()
    {
        var activePhaseWindow = ReadTimeSpan(
            "SQUADS_CODEX_ACTIVE_PHASE_HOURS",
            TimeSpan.FromHours(12),
            minutesPerUnit: 60);
        var visibleIdleWindow = ReadTimeSpan(
            "SQUADS_CODEX_VISIBLE_IDLE_MINUTES",
            TimeSpan.FromMinutes(30));
        var configured = Environment.GetEnvironmentVariable("SQUADS_CODEX_SESSIONS_ROOT");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return new CodexSessionsOptions(configured, activePhaseWindow, visibleIdleWindow);
        }

        return new CodexSessionsOptions(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".codex",
            "sessions"), activePhaseWindow, visibleIdleWindow);
    }

    private static TimeSpan ReadTimeSpan(string variableName, TimeSpan fallback, double minutesPerUnit = 1)
    {
        var raw = Environment.GetEnvironmentVariable(variableName);
        return double.TryParse(raw, out var unitValue) && unitValue > 0
            ? TimeSpan.FromMinutes(unitValue * minutesPerUnit)
            : fallback;
    }
}
