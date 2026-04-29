using Squads.Core.Contracts;

namespace Squads.Core.Monitor.Transcripts;

internal sealed record SessionTranscriptObservation(
    SessionKey Key,
    string Path,
    string? Title,
    string? Preview,
    DateTimeOffset ObservedAt);
