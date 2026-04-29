using System.Collections.Concurrent;
using Squads.Core.Contracts;
using Squads.Core.Monitor.Sessions;
using StreamJsonRpc;

namespace Squads.Core.LocalRpc;

internal sealed class LocalRpcSessionSubscriptionHub
{
    private readonly ConcurrentDictionary<JsonRpc, byte> subscribers = new();
    private readonly SessionStore sessions;
    private readonly SessionProjectionMapper projections;

    public LocalRpcSessionSubscriptionHub(
        SessionStore sessions,
        SessionProjectionMapper projections)
    {
        this.sessions = sessions;
        this.projections = projections;
        sessions.Changed += OnSessionsChanged;
    }

    public SessionProjection[] Subscribe(JsonRpc rpc, bool includeInactive)
    {
        subscribers.TryAdd(rpc, 0);
        return Project(includeInactive);
    }

    public void Unsubscribe(JsonRpc rpc)
    {
        subscribers.TryRemove(rpc, out _);
    }

    private void OnSessionsChanged(object? sender, EventArgs args)
    {
        var payload = new LocalRpcSessionsChanged(ProjectActive());
        foreach (var rpc in subscribers.Keys)
        {
            _ = NotifySubscriberAsync(rpc, payload);
        }
    }

    private async Task NotifySubscriberAsync(
        JsonRpc rpc,
        LocalRpcSessionsChanged payload)
    {
        try
        {
            await rpc.NotifyWithParameterObjectAsync(LocalRpcMethods.SessionsChanged, payload);
        }
        catch (ObjectDisposedException)
        {
            Unsubscribe(rpc);
        }
        catch (InvalidOperationException)
        {
            Unsubscribe(rpc);
        }
    }

    private SessionProjection[] ProjectActive()
    {
        return Project(includeInactive: false);
    }

    private SessionProjection[] Project(bool includeInactive)
    {
        var snapshot = includeInactive
            ? sessions.AllSnapshot()
            : sessions.ActiveSnapshot();
        return projections.Project(snapshot);
    }
}
