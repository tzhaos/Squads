using Squads.Core.Contracts;

namespace Squads.Core.Locations;

public sealed record SessionLocationResolution(
    SessionLocation? Primary,
    IReadOnlyList<SessionLocation> Candidates);
