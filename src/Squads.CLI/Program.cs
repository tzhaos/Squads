using System.CommandLine;
using Squads.Core.Hooks;
using Squads.Core.Hooks.Configuration;
using Squads.Core.Contracts;
using Squads.Core.Monitor;
using Squads.Core.Monitor.Hooks;
using Squads.Core.Monitor.Sessions;
using Squads.Core.Contracts.Json;
using System.Text.Json;

var rootCommand = new RootCommand("Squads local monitor and Codex hook tooling.");
rootCommand.Subcommands.Add(CreateMonitorCommand());
rootCommand.Subcommands.Add(CreateHookCommand());
rootCommand.Subcommands.Add(CreateSessionsCommand());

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
    var pipeNameOption = new Option<string>("--pipe-name")
    {
        Description = "Named pipe used for local hook delivery.",
        DefaultValueFactory = _ => CodexHookOptions.PipeNameFromEnvironment()
    };
    var timeoutOption = new Option<int>("--timeout-ms")
    {
        Description = "Delivery timeout in milliseconds.",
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
        pipeNameOption,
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
            PipeName: parseResult.GetValue(pipeNameOption) ?? CodexHookOptions.DefaultPipeName,
            TimeoutMs: parseResult.GetValue(timeoutOption),
            Debug: parseResult.GetValue(debugOption),
            Strict: parseResult.GetValue(strictOption),
            DryRun: parseResult.GetValue(dryRunOption)));
    });

    return command;
}

static Command CreateSessionsCommand()
{
    var allOption = new Option<bool>("--all")
    {
        Description = "Include inactive sessions."
    };
    var liveOption = new Option<bool>("--live")
    {
        Description = "Read the running monitor over local named pipe instead of scanning rollout files."
    };
    var timeoutOption = new Option<int>("--timeout-ms")
    {
        Description = "Local monitor query timeout in milliseconds.",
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

    var command = new Command("sessions", "Print Codex sessions from local rollout files.")
    {
        allOption,
        liveOption,
        timeoutOption
    };
    command.SetAction(async parseResult =>
    {
        var includeInactive = parseResult.GetValue(allOption);
        var sessions = parseResult.GetValue(liveOption)
            ? await NamedPipeSessionClient
                .CreateDefault(TimeSpan.FromMilliseconds(parseResult.GetValue(timeoutOption)))
                .ReadAsync(includeInactive)
            : ReadRolloutSessions(includeInactive);
        Console.WriteLine(JsonSerializer.Serialize(sessions, JsonDefaults.Web));
        return 0;
    });

    return command;
}

static SessionState[] ReadRolloutSessions(bool includeInactive)
{
    var reader = SessionSnapshotReader.CreateDefault();
    return includeInactive
        ? reader.ReadAll()
        : reader.ReadActive();
}
