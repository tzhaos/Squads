using System.Text.Json;
using Squads.Core.Agents;

namespace Squads.Core.Monitor.Hooks;

internal sealed class LocalHookConnector(
    HookEnvelopeMapper mapper,
    IAgentEventSink sink)
{
    public void PublishHookDeliveryPayload(JsonElement body)
    {
        sink.Publish(mapper.FromHookDeliveryPayload(body));
    }
}
