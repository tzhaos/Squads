namespace Squads.Core.Monitor.Configuration;

internal sealed record SessionVisibilityOptions(
    TimeSpan ActivePhaseWindow,
    TimeSpan VisibleIdleWindow,
    TimeSpan TranscriptPollInterval)
{
    public static SessionVisibilityOptions FromEnvironment()
    {
        var activePhaseWindow = ReadHours(
            "SQUADS_ACTIVE_PHASE_HOURS",
            TimeSpan.FromHours(12));
        var visibleIdleWindow = ReadMinutes(
            "SQUADS_VISIBLE_IDLE_MINUTES",
            TimeSpan.FromMinutes(30));
        var transcriptPollInterval = ReadSeconds(
            "SQUADS_TRANSCRIPT_POLL_SECONDS",
            TimeSpan.FromSeconds(2));

        return new SessionVisibilityOptions(activePhaseWindow, visibleIdleWindow, transcriptPollInterval);
    }

    private static TimeSpan ReadHours(string variableName, TimeSpan fallback)
    {
        return Read(variableName, fallback, TimeSpan.FromHours(1));
    }

    private static TimeSpan ReadMinutes(string variableName, TimeSpan fallback)
    {
        return Read(variableName, fallback, TimeSpan.FromMinutes(1));
    }

    private static TimeSpan ReadSeconds(string variableName, TimeSpan fallback)
    {
        return Read(variableName, fallback, TimeSpan.FromSeconds(1));
    }

    private static TimeSpan Read(string variableName, TimeSpan fallback, TimeSpan unit)
    {
        var raw = Environment.GetEnvironmentVariable(variableName);
        return double.TryParse(raw, out var unitValue) && unitValue > 0
            ? TimeSpan.FromTicks((long)(unit.Ticks * unitValue))
            : fallback;
    }
}
