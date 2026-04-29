namespace Squads.Core.Hooks.Infrastructure;

internal sealed record HookDeliveryResult(bool IsSuccess, string? Error = null);
