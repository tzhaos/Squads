using System.Text.Json;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Hooks;

internal sealed class HookIngestionService(HookEnvelopeMapper mapper, SessionStore store)
{
    public void ApplyHookDeliveryPayload(JsonElement body)
    {
        var hook = mapper.FromHookDeliveryPayload(body);
        store.ApplyHook(hook);
    }
}
