using Squads.Core.Contracts;

namespace Squads.Core.Monitor.Transcripts;

internal sealed record SessionTranscriptSource(
    SessionKey Key,
    string Path,
    DateTimeOffset LastObservedActivity);
