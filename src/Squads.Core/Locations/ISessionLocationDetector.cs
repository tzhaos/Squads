using Squads.Core.Contracts;

namespace Squads.Core.Locations;

public interface ISessionLocationDetector
{
    string DetectorId { get; }

    IReadOnlyList<SessionLocation> Detect(SessionLocationContext context);
}
