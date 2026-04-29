using System.Text.Json;
using Squads.Core.Agents;
using Squads.Core.Contracts;
using Squads.Core.Locations;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;
using StreamJsonRpc;

namespace Squads.Core.LocalRpc;

internal sealed class LocalRpcEndpoint(
    AgentCatalog agents,
    LocalHookConnector hooks,
    SessionStore sessions,
    SessionProjectionMapper projections,
    LocalRpcSessionSubscriptionHub subscriptions,
    SessionLocationActivationService locationActivation)
{
    private JsonRpc? rpc;

    public void Attach(JsonRpc attachedRpc)
    {
        rpc = attachedRpc;
    }

    [JsonRpcMethod(LocalRpcMethods.AgentEvent, UseSingleObjectParameterDeserialization = true)]
    public string AgentEvent(JsonElement payload)
    {
        hooks.PublishHookDeliveryPayload(payload.Clone());
        return "ok";
    }

    [JsonRpcMethod(LocalRpcMethods.AgentsQuery, UseSingleObjectParameterDeserialization = true)]
    public AgentProjection[] AgentsQuery(LocalRpcAgentQuery? query)
    {
        return agents.Query();
    }

    [JsonRpcMethod(LocalRpcMethods.SessionsQuery, UseSingleObjectParameterDeserialization = true)]
    public SessionProjection[] SessionsQuery(LocalRpcSessionQuery? query)
    {
        var snapshot = query?.IncludeInactive == true
            ? sessions.AllSnapshot()
            : sessions.ActiveSnapshot();
        return projections.Project(snapshot);
    }

    [JsonRpcMethod(LocalRpcMethods.SessionsSubscribe, UseSingleObjectParameterDeserialization = true)]
    public SessionProjection[] SessionsSubscribe(LocalRpcSessionQuery? query)
    {
        if (rpc is null)
        {
            throw new InvalidOperationException("JSON-RPC connection is not attached.");
        }

        return subscriptions.Subscribe(rpc, query?.IncludeInactive == true);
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
