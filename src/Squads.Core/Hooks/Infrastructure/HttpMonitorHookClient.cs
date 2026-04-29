using System.Net;
using System.Net.Http.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Hooks.Infrastructure;

internal sealed class HttpMonitorHookClient(Uri endpoint, TimeSpan timeout) : IDisposable
{
    private readonly HttpClient client = new()
    {
        Timeout = timeout
    };

    public async Task<MonitorDeliveryResult> DeliverAsync(HookDeliveryEnvelope envelope)
    {
        using var response = await client.PostAsJsonAsync(endpoint, envelope, JsonDefaults.Web);
        return new MonitorDeliveryResult(response.IsSuccessStatusCode, response.StatusCode);
    }

    public void Dispose()
    {
        client.Dispose();
    }
}

internal sealed record MonitorDeliveryResult(bool IsSuccess, HttpStatusCode? StatusCode);
