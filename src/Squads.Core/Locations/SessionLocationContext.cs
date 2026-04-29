using Squads.Core.Contracts;

namespace Squads.Core.Locations;

public sealed record SessionLocationContext(
    string? WorkingDirectory,
    HookProcessInfo? Process,
    HookTerminalInfo? Terminal,
    string? SourceApp,
    DateTimeOffset ObservedAt);
