using System.Text.Json;
using Squads.Core.Contracts.Json;
using Squads.Core.Hooks.Configuration;
using Squads.Core.Hooks.Domain;
using Squads.Core.Hooks.Infrastructure;

namespace Squads.Core.Hooks.Application;

internal static class HookForwardingApplication
{
    public static async Task<int> RunAsync(CodexHookOptions options)
    {
        try
        {
            var stdin = await Console.In.ReadToEndAsync();
            var processInfo = SystemProcessInfoProvider.GetCurrent(Environment.GetCommandLineArgs());
            var terminalInfo = TerminalInfoProvider.GetCurrent();
            var envelope = HookDeliveryEnvelopeFactory.Create(stdin, options.Source, processInfo, terminalInfo);

            if (options.DryRun)
            {
                Console.WriteLine(JsonSerializer.Serialize(envelope, JsonDefaults.Web));
                return 0;
            }

            using var client = new HttpMonitorHookClient(options.Endpoint, TimeSpan.FromMilliseconds(options.TimeoutMs));
            var result = await client.DeliverAsync(envelope);
            if (!result.IsSuccess && options.Debug)
            {
                Console.Error.WriteLine($"Squads Codex hook: monitor returned HTTP {(int?)result.StatusCode ?? 0}.");
            }
        }
        catch (Exception ex) when (!options.Strict)
        {
            if (options.Debug)
            {
                Console.Error.WriteLine($"Squads Codex hook: {ex.GetType().Name}: {ex.Message}");
            }
        }
        catch (Exception ex)
        {
            if (options.Debug)
            {
                Console.Error.WriteLine($"Squads Codex hook: {ex}");
            }

            return 1;
        }

        return 0;
    }
}
