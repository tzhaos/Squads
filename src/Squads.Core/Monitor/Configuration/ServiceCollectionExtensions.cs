using Microsoft.Extensions.DependencyInjection;
using Squads.Core.LocalRpc;
using Squads.Core.Locations;
using Squads.Core.Monitor.Codex;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;
using Squads.Core.Monitor.Transcripts;
using Squads.Core.Pipes;

namespace Squads.Core.Monitor.Configuration;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSquadsMonitor(this IServiceCollection services)
    {
        services.AddSingleton(SessionVisibilityOptions.FromEnvironment());
        services.AddSingleton(CodexStateStoreOptions.FromEnvironment());
        services.AddSingleton<SessionStore>();
        services.AddSingleton<ICodexThreadStateSource, SqliteCodexThreadStateSource>();
        services.AddSingleton<CodexDesktopLocationResolver>();
        services.AddSingleton<SessionTranscriptReader>();
        services.AddSingleton<HookEnvelopeMapper>();
        services.AddSingleton<HookIngestionService>();
        services.AddSingleton<ISessionLocationActivator, WindowsSessionLocationActivator>();
        services.AddSingleton<SessionLocationActivationService>();
        services.AddHostedService<CodexStateStoreMonitor>();
        services.AddHostedService<SessionTranscriptMonitor>();
        services.AddSingleton<LocalRpcServer>();
        services.AddHostedService(provider => provider.GetRequiredService<LocalRpcServer>());
        services.AddSingleton<PipeServer>();
        services.AddHostedService(provider => provider.GetRequiredService<PipeServer>());

        return services;
    }
}
