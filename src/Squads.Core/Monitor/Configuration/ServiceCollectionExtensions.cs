using Microsoft.Extensions.DependencyInjection;
using Squads.Core.Locations;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;
using Squads.Core.Pipes;

namespace Squads.Core.Monitor.Configuration;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSquadsMonitor(this IServiceCollection services)
    {
        services.AddSingleton(SessionVisibilityOptions.FromEnvironment());
        services.AddSingleton<SessionStore>();
        services.AddSingleton<HookEnvelopeMapper>();
        services.AddSingleton<HookIngestionService>();
        services.AddSingleton<ISessionLocationActivator, WindowsSessionLocationActivator>();
        services.AddSingleton<PipeServer>();
        services.AddHostedService(provider => provider.GetRequiredService<PipeServer>());

        return services;
    }
}
