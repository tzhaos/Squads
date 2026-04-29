using Squads.Core.Agents;
using Squads.Core.Contracts;

namespace Squads.Core.Monitor.Sessions;

internal sealed class SessionProjectionMapper(AgentCatalog agents)
{
    public SessionProjection[] Project(IEnumerable<SessionState> sessions)
    {
        return sessions
            .Select(Project)
            .ToArray();
    }

    private SessionProjection Project(SessionState session)
    {
        return new SessionProjection(
            AgentId: session.AgentId,
            ExternalSessionId: session.ExternalSessionId,
            Title: session.Title,
            Phase: session.Phase,
            CurrentAction: session.CurrentAction,
            Cwd: session.Cwd,
            TranscriptReference: session.SourcePath,
            Location: session.Location,
            CandidateLocations: ProjectCandidateLocations(session.AgentId, session.CandidateLocations),
            Capabilities: agents.CapabilitiesFor(session.AgentId),
            LastActivity: session.LastActivity);
    }

    private static IReadOnlyList<SessionLocation> ProjectCandidateLocations(
        string agentId,
        IReadOnlyList<SessionLocation> candidates)
    {
        var visibleCandidates = HideLowValueFallbacks(agentId, candidates);

        return visibleCandidates
            .GroupBy(ProjectionIdentity)
            .Select(group => group
                .OrderByDescending(location => location.Confidence)
                .ThenBy(location => location.WindowHandle is null)
                .ThenByDescending(location => location.ObservedAt)
                .First())
            .OrderByDescending(location => location.Confidence)
            .ThenBy(location => location.WindowHandle is null)
            .ToArray();
    }

    private static IEnumerable<SessionLocation> HideLowValueFallbacks(
        string agentId,
        IReadOnlyList<SessionLocation> candidates)
    {
        var filtered = candidates.Any(candidate => candidate.Kind != SessionLocationKind.Unknown)
            ? candidates.Where(candidate => candidate.Kind != SessionLocationKind.Unknown)
            : candidates;

        if (agentId == AgentIds.Claude
            && candidates.Any(candidate => candidate.Kind is SessionLocationKind.VSCode or SessionLocationKind.WindowsTerminal))
        {
            filtered = filtered.Where(candidate => candidate.Kind != SessionLocationKind.ClaudeDesktop);
        }

        return filtered;
    }

    private static string ProjectionIdentity(SessionLocation location)
    {
        if (!string.IsNullOrWhiteSpace(location.WorkingDirectory))
        {
            return $"{location.Kind}:{location.WorkingDirectory}";
        }

        return location.WindowHandle is { } handle && handle != 0
            ? $"{location.Kind}:window:{handle}"
            : location.ProcessId is { } processId
                ? $"{location.Kind}:process:{processId}"
                : $"{location.Kind}:{location.TerminalSessionId}";
    }
}
