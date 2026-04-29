namespace Squads.Core.Monitor.Configuration;

internal sealed record SessionVisibilityOptions(
    TimeSpan ActivePhaseWindow,
    TimeSpan VisibleIdleWindow)
{
    public static SessionVisibilityOptions FromEnvironment()
    {
        var activePhaseWindow = ReadTimeSpan(
            "SQUADS_ACTIVE_PHASE_HOURS",
            TimeSpan.FromHours(12),
            minutesPerUnit: 60);
        var visibleIdleWindow = ReadTimeSpan(
            "SQUADS_VISIBLE_IDLE_MINUTES",
            TimeSpan.FromMinutes(30));

        return new SessionVisibilityOptions(activePhaseWindow, visibleIdleWindow);
    }

    private static TimeSpan ReadTimeSpan(string variableName, TimeSpan fallback, double minutesPerUnit = 1)
    {
        var raw = Environment.GetEnvironmentVariable(variableName);
        return double.TryParse(raw, out var unitValue) && unitValue > 0
            ? TimeSpan.FromMinutes(unitValue * minutesPerUnit)
            : fallback;
    }
}
