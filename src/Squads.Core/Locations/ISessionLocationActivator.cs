using Squads.Core.Contracts;

namespace Squads.Core.Locations;

public interface ISessionLocationActivator
{
    bool CanActivate(SessionLocation location);

    Task<SessionLocationActivationResult> ActivateAsync(
        SessionLocation location,
        CancellationToken cancellationToken);
}
