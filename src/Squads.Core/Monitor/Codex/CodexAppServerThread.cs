namespace Squads.Core.Monitor.Codex;

internal sealed record CodexAppServerThread(
    string Id,
    string? Name,
    string? Preview,
    string? Cwd,
    string? Path,
    string? Source,
    string? StatusType,
    IReadOnlyList<string> ActiveFlags,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
