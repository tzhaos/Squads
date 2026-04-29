namespace Squads.Core.Locations;

public sealed record SessionLocationActivationResult(
    bool Success,
    string? Message);
