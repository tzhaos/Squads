namespace Squads.Core.Locations;

public sealed class SessionLocationResolver(IEnumerable<ISessionLocationDetector> detectors)
{
    public SessionLocationResolution Resolve(SessionLocationContext context)
    {
        var candidates = detectors
            .SelectMany(detector => detector.Detect(context))
            .OrderByDescending(location => location.Confidence)
            .ThenByDescending(location => location.ObservedAt)
            .ToArray();

        return new SessionLocationResolution(
            Primary: candidates.FirstOrDefault(),
            Candidates: candidates);
    }

    public static SessionLocationResolver CreateDefault()
    {
        return new SessionLocationResolver(
        [
            new WindowsSessionLocationDetector(),
            new HookMetadataLocationDetector()
        ]);
    }
}
