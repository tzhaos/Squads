namespace Squads.Core.Pipes;

internal sealed record PipeDeliveryResult(bool IsSuccess, string? Error = null);
