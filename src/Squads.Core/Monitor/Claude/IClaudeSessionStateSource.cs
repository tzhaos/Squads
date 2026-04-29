namespace Squads.Core.Monitor.Claude;

internal interface IClaudeSessionStateSource
{
    IReadOnlyList<ClaudeSessionState> ReadSessions();
}
