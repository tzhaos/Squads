using System.Text.Json;
using Newtonsoft.Json.Linq;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;
using Squads.Core.Locations;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;
using StreamJsonRpc;

namespace Squads.Core.LocalRpc;

internal sealed class LocalRpcEndpoint(
    LocalHookConnector hooks,
    SessionStore sessions,
    SessionLocationActivationService locationActivation)
{
    [JsonRpcMethod(LocalRpcMethods.AgentEvent, UseSingleObjectParameterDeserialization = true)]
    public string AgentEvent(JToken payload)
    {
        using var document = JsonDocument.Parse(payload.ToString());
        hooks.PublishHookDeliveryPayload(document.RootElement.Clone());
        return "ok";
    }

    [JsonRpcMethod(LocalRpcMethods.SessionsQuery, UseSingleObjectParameterDeserialization = true)]
    public SessionState[] SessionsQuery(LocalRpcSessionQuery? query)
    {
        return query?.IncludeInactive == true
            ? sessions.AllSnapshot()
            : sessions.ActiveSnapshot();
    }

    [JsonRpcMethod(LocalRpcMethods.SessionLocationActivate, UseSingleObjectParameterDeserialization = true)]
    public Task<SessionLocationActivationResult> SessionLocationActivate(
        LocalRpcSessionLocationActivateRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.AgentId)
            || string.IsNullOrWhiteSpace(request.ExternalSessionId))
        {
            return Task.FromResult(new SessionLocationActivationResult(
                false,
                "Invalid session location activation request."));
        }

        return locationActivation.ActivateAsync(
            new SessionKey(request.AgentId, request.ExternalSessionId),
            cancellationToken);
    }
}
