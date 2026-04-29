using Squads.Core.Contracts.Json;
using StreamJsonRpc;

namespace Squads.Core.LocalRpc;

internal static class LocalRpcMessageFormatter
{
    public static SystemTextJsonFormatter Create()
    {
        return new SystemTextJsonFormatter
        {
            JsonSerializerOptions = JsonDefaults.Web
        };
    }
}
