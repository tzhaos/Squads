using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Endpoints;

internal static class MonitorEndpoints
{
    public static IEndpointRouteBuilder MapSquadsMonitorEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/", () => Results.Json(new
        {
            service = "Squads.Core.Monitor",
            status = "ok"
        }));

        endpoints.MapGet("/health", () => Results.Ok("ok"));
        endpoints.MapGet("/sessions", (SessionStore store) => Results.Json(store.ActiveSnapshot()));
        endpoints.MapGet("/sessions/all", (SessionStore store) => Results.Json(store.AllSnapshot()));
        endpoints.MapPost(MonitorDefaults.HookPath, (JsonElement body, HookIngestionService hooks) =>
        {
            hooks.ApplyHookDeliveryPayload(body);
            return Results.NoContent();
        });

        return endpoints;
    }
}
