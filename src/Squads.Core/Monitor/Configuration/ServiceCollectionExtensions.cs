using Microsoft.Extensions.DependencyInjection;
using Squads.Core.Locations;
using Squads.Core.Monitor.Claude;
using Squads.Core.Monitor.Codex;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;
using Squads.Core.Pipes;

namespace Squads.Core.Monitor.Configuration;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSquadsMonitor(this IServiceCollection services)
    {
        services.AddSingleton(SessionVisibilityOptions.FromEnvironment());
        services.AddSingleton(CodexStateStoreOptions.FromEnvironment());
        services.AddSingleton(ClaudeSessionMonitorOptions.FromEnvironment());
        services.AddSingleton<SessionStore>();
        services.AddSingleton<ICodexThreadStateSource, SqliteCodexThreadStateSource>();
        services.AddSingleton<CodexDesktopLocationResolver>();
        services.AddSingleton<IClaudeSessionStateSource, FileSystemClaudeSessionStateSource>();
        services.AddSingleton<ClaudeSessionLocationResolver>();
        services.AddSingleton<HookEnvelopeMapper>();
        services.AddSingleton<HookIngestionService>();
        services.AddSingleton<ISessionLocationActivator, WindowsSessionLocationActivator>();
        services.AddHostedService<CodexStateStoreMonitor>();
        services.AddHostedService<ClaudeSessionMonitor>();
        services.AddSingleton<PipeServer>();
        services.AddHostedService(provider => provider.GetRequiredService<PipeServer>());

        return services;
    }
}
