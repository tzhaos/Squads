using System.Text.Json;

namespace Squads.Core.Contracts;

public sealed record HookDeliveryEnvelope(
    Guid Id,
    string Provider,
    string Source,
    string? EventType,
    string? SessionId,
    string? Cwd,
    HookProcessInfo Process,
    HookTerminalInfo Terminal,
    IReadOnlyDictionary<string, string> Metadata,
    JsonElement? Payload,
    string? RawStdin,
    DateTimeOffset SentAt);

public sealed record HookProcessInfo(
    int Pid,
    int? ParentPid,
    string? ProcessName,
    string? ExecutablePath,
    IReadOnlyList<string> Arguments);

public sealed record HookTerminalInfo(
    string? SessionName,
    string? WindowsTerminalSession,
    string? TerminalProgram,
    bool IsInputRedirected,
    bool IsOutputRedirected);
