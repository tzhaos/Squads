using Microsoft.Extensions.DependencyInjection;
using Squads.Core.Agents;
using Squads.Core.LocalRpc;
using Squads.Core.Locations;
using Squads.Core.Monitor.Claude;
using Squads.Core.Monitor.Codex;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;
using Squads.Core.Monitor.Transcripts;

namespace Squads.Core.Monitor.Configuration;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSquadsMonitor(this IServiceCollection services)
    {
        services.AddSingleton(SessionVisibilityOptions.FromEnvironment());
        services.AddSingleton(CodexAppServerOptions.FromEnvironment());
        services.AddSingleton<AgentCatalog>();
        services.AddSingleton(SessionLocationResolver.CreateDefault());
        services.AddSingleton<SessionReducer>();
        services.AddSingleton<SessionStore>();
        services.AddSingleton<SessionProjectionMapper>();
        services.AddSingleton<LocalRpcSessionSubscriptionHub>();
        services.AddSingleton<IAgentEventSink, SessionAgentEventSink>();
        services.AddSingleton<CodexDesktopLocationResolver>();
        services.AddSingleton<CodexAppServerMapper>();
        services.AddSingleton<SessionTranscriptReader>();
        services.AddSingleton<HookEnvelopeMapper>();
        services.AddSingleton<LocalHookConnector>();
        services.AddSingleton<ISessionLocationActivator, WindowsSessionLocationActivator>();
        services.AddSingleton<SessionLocationActivationService>();
        services.AddSingleton<IAgentConnector, CodexAppServerConnector>();
        services.AddSingleton<IAgentConnector, ClaudeTranscriptConnector>();
        services.AddSingleton<IAgentConnector, KnownTranscriptConnector>();
        services.AddHostedService<AgentConnectorSupervisor>();
        services.AddSingleton<LocalRpcServer>();
        services.AddHostedService(provider => provider.GetRequiredService<LocalRpcServer>());

        return services;
    }
}
