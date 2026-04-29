using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Squads.Core.Monitor.Configuration;
using Squads.Core.Monitor.Endpoints;

namespace Squads.Core.Monitor;

public static class SquadsMonitor
{
    public static async Task RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddSquadsMonitor();

        var app = builder.Build();
        app.MapSquadsMonitorEndpoints();
        app.Urls.Add(MonitorDefaults.ListenUrl);
        await app.StartAsync(cancellationToken);
        await app.WaitForShutdownAsync(cancellationToken);
    }
}
