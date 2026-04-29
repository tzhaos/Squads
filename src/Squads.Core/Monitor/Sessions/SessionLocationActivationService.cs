using Squads.Core.Contracts;
using Squads.Core.Locations;

namespace Squads.Core.Monitor.Sessions;

internal sealed class SessionLocationActivationService(
    SessionStore sessions,
    ISessionLocationActivator locationActivator)
{
    public async Task<SessionLocationActivationResult> ActivateAsync(
        SessionKey key,
        CancellationToken cancellationToken)
    {
        var session = sessions.Find(key);
        if (session is null)
        {
            return new SessionLocationActivationResult(
                false,
                $"Session not found: {key.AgentId}/{key.ExternalSessionId}.");
        }

        var activationLocation = ActivationLocations(session).FirstOrDefault(locationActivator.CanActivate);
        if (activationLocation is null)
        {
            return session.Location is null && session.CandidateLocations.Count == 0
                ? new SessionLocationActivationResult(false, "Session has no known location.")
                : new SessionLocationActivationResult(
                    false,
                    "Session location has no window handle or process id to activate.");
        }

        return await locationActivator.ActivateAsync(activationLocation, cancellationToken);
    }

    private static IReadOnlyList<SessionLocation> ActivationLocations(SessionState session)
    {
        var locations = new List<SessionLocation>();
        if (session.Location is not null)
        {
            locations.Add(session.Location);
        }

        locations.AddRange(session.CandidateLocations);
        return locations
            .DistinctBy(location => location.WindowHandle is { } handle && handle != 0
                ? $"window:{handle}"
                : $"process:{location.ProcessId}")
            .OrderByDescending(location => location.Confidence)
            .ToArray();
    }
}
