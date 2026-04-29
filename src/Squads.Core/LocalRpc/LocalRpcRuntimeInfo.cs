namespace Squads.Core.LocalRpc;

public sealed record LocalRpcRuntimeInfo(
    int ProtocolVersion,
    int Pid,
    Guid ServerId,
    string Url,
    string AuthToken,
    DateTimeOffset StartedAt)
{
    public const int CurrentProtocolVersion = 1;
}
