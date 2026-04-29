using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Squads.Core.Monitor.Configuration;

namespace Squads.Core.Monitor;

public static class SquadsMonitor
{
    public static async Task RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddSquadsMonitor();

        await builder.Build().RunAsync(cancellationToken);
    }
}
