namespace Squads.Core.LocalRpc;

public sealed record LocalRpcDeliveryResult(bool IsSuccess, string? Error)
{
    public static LocalRpcDeliveryResult Success { get; } = new(true, null);

    public static LocalRpcDeliveryResult Failure(string error)
    {
        return new LocalRpcDeliveryResult(false, error);
    }
}
