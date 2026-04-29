namespace Squads.Core.Contracts;

public sealed record SessionLocationHint(
    string? WorkingDirectory,
    HookProcessInfo? Process,
    HookTerminalInfo? Terminal,
    string? SourceApp,
    DateTimeOffset ObservedAt);
