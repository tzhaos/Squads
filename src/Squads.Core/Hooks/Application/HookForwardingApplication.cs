using System.Text.Json;
using Squads.Core.Contracts.Json;
using Squads.Core.Hooks.Configuration;
using Squads.Core.Hooks.Domain;
using Squads.Core.Hooks.Infrastructure;
using Squads.Core.Pipes;

namespace Squads.Core.Hooks.Application;

internal static class HookForwardingApplication
{
    public static async Task<int> RunAsync(AgentHookOptions options)
    {
        try
        {
            var stdin = await Console.In.ReadToEndAsync();
            var processInfo = SystemProcessInfoProvider.GetCurrent(Environment.GetCommandLineArgs());
            var terminalInfo = TerminalInfoProvider.GetCurrent();
            var envelope = HookDeliveryEnvelopeFactory.Create(
                stdin,
                options.AgentId,
                options.Source,
                processInfo,
                terminalInfo);

            if (options.DryRun)
            {
                Console.WriteLine(JsonSerializer.Serialize(envelope, JsonDefaults.Web));
                return 0;
            }

            var result = await DeliverAsync(options, envelope);
            if (!result.IsSuccess && options.Debug)
            {
                Console.Error.WriteLine($"Squads {options.AgentId} hook: pipe delivery failed: {result.Error ?? "unknown error"}.");
            }
        }
        catch (Exception ex) when (!options.Strict)
        {
            if (options.Debug)
            {
                Console.Error.WriteLine($"Squads {options.AgentId} hook: {ex.GetType().Name}: {ex.Message}");
            }
        }
        catch (Exception ex)
        {
            if (options.Debug)
            {
                Console.Error.WriteLine($"Squads {options.AgentId} hook: {ex}");
            }

            return 1;
        }

        return 0;
    }

    private static async Task<PipeDeliveryResult> DeliverAsync(
        AgentHookOptions options,
        Contracts.HookDeliveryEnvelope envelope)
    {
        var timeout = TimeSpan.FromMilliseconds(options.TimeoutMs);
        var pipeClient = new PipeHookClient(options.PipeName, timeout);
        return await pipeClient.DeliverAsync(envelope);
    }
}
