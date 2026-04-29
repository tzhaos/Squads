using System.CommandLine;
using Squads.Core.Hooks;
using Squads.Core.Hooks.Configuration;
using Squads.Core.Monitor;

var rootCommand = new RootCommand("Squads local monitor and Codex hook tooling.");
rootCommand.Subcommands.Add(CreateMonitorCommand());
rootCommand.Subcommands.Add(CreateHookCommand());

return await rootCommand.Parse(args).InvokeAsync();

static Command CreateMonitorCommand()
{
    var command = new Command("monitor", "Start the local Codex session monitor.");
    command.SetAction(async (_, cancellationToken) =>
    {
        await SquadsMonitor.RunAsync([], cancellationToken);
        return 0;
    });

    return command;
}

static Command CreateHookCommand()
{
    var command = new Command("hook", "Receive hook payloads from supported tools.");
    command.Subcommands.Add(CreateCodexHookCommand());
    return command;
}

static Command CreateCodexHookCommand()
{
    var sourceOption = new Option<string>("--source")
    {
        Description = "Hook source label.",
        DefaultValueFactory = _ => CodexHookOptions.DefaultSource
    };
    var endpointOption = new Option<Uri>("--endpoint")
    {
        Description = "Monitor hook endpoint.",
        DefaultValueFactory = _ => CodexHookOptions.EndpointFromEnvironment()
    };
    var timeoutOption = new Option<int>("--timeout-ms")
    {
        Description = "HTTP timeout in milliseconds.",
        DefaultValueFactory = _ => CodexHookOptions.DefaultTimeoutMs
    };
    timeoutOption.Validators.Add(result =>
    {
        var timeoutMs = result.GetValueOrDefault<int>();
        if (timeoutMs is < 100 or > 30_000)
        {
            result.AddError("--timeout-ms must be between 100 and 30000.");
        }
    });

    var debugOption = new Option<bool>("--debug")
    {
        Description = "Write hook delivery failures to stderr.",
        DefaultValueFactory = _ => CodexHookOptions.DebugFromEnvironment()
    };
    var strictOption = new Option<bool>("--strict")
    {
        Description = "Return exit code 1 on hook delivery failures."
    };
    var dryRunOption = new Option<bool>("--dry-run")
    {
        Description = "Print the generated hook envelope instead of sending it."
    };

    var command = new Command("codex", "Forward a Codex hook payload from stdin to the monitor.")
    {
        sourceOption,
        endpointOption,
        timeoutOption,
        debugOption,
        strictOption,
        dryRunOption
    };
    command.SetAction(parseResult =>
    {
        var source = parseResult.GetValue(sourceOption);
        return CodexHookForwarder.RunAsync(new CodexHookOptions(
            Source: string.IsNullOrWhiteSpace(source) ? CodexHookOptions.DefaultSource : source,
            Endpoint: parseResult.GetValue(endpointOption) ?? CodexHookOptions.DefaultEndpoint,
            TimeoutMs: parseResult.GetValue(timeoutOption),
            Debug: parseResult.GetValue(debugOption),
            Strict: parseResult.GetValue(strictOption),
            DryRun: parseResult.GetValue(dryRunOption)));
    });

    return command;
}
