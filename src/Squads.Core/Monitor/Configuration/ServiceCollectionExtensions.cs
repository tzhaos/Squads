using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Rollouts;
using Squads.Core.Monitor.Sessions;

namespace Squads.Core.Monitor.Configuration;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSquadsMonitor(this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

        services.AddSingleton(CodexSessionsOptions.FromEnvironment());
        services.AddSingleton<SessionStore>();
        services.AddSingleton<HookEnvelopeMapper>();
        services.AddSingleton<HookIngestionService>();
        services.AddSingleton<CodexRolloutParser>();
        services.AddSingleton<CodexSessionsWatcher>();
        services.AddHostedService(provider => provider.GetRequiredService<CodexSessionsWatcher>());

        return services;
    }
}
