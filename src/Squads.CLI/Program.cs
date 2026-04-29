using System.CommandLine;
using Squads.Core.Hooks;
using Squads.Core.Hooks.Configuration;
using Squads.Core.Contracts;
using Squads.Core.Monitor;
using Squads.Core.Contracts.Json;
using Squads.Core.LocalRpc;
using System.Text.Json;

var rootCommand = new RootCommand("Squads local session monitor and hook tooling.");
rootCommand.Subcommands.Add(CreateMonitorCommand());
rootCommand.Subcommands.Add(CreateHookCommand());
rootCommand.Subcommands.Add(CreateAgentsCommand());
rootCommand.Subcommands.Add(CreateSessionsCommand());
rootCommand.Subcommands.Add(CreateJumpCommand());

return await rootCommand.Parse(args).InvokeAsync();

static Command CreateMonitorCommand()
{
    var command = new Command("monitor", "Start the local session monitor.");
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
    command.Subcommands.Add(CreateAgentHookCommand(AgentIds.Codex, "Forward a Codex hook payload from stdin to the monitor."));
    command.Subcommands.Add(CreateAgentHookCommand(AgentIds.Claude, "Forward a Claude Code hook payload from stdin to the monitor."));
    command.Subcommands.Add(CreateHookInstallCommand());
    return command;
}

static Command CreateAgentHookCommand(string agentId, string description)
{
    var sourceOption = new Option<string>("--source")
    {
        Description = "Hook source label.",
        DefaultValueFactory = _ => agentId
    };
    var timeoutOption = new Option<int>("--timeout-ms")
    {
        Description = "Delivery timeout in milliseconds.",
        DefaultValueFactory = _ => AgentHookOptions.DefaultTimeoutMs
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
        DefaultValueFactory = _ => AgentHookOptions.DebugFromEnvironment(agentId)
    };
    var strictOption = new Option<bool>("--strict")
    {
        Description = "Return exit code 1 on hook delivery failures."
    };
    var dryRunOption = new Option<bool>("--dry-run")
    {
        Description = "Print the generated hook envelope instead of sending it."
    };

    var command = new Command(agentId, description)
    {
        sourceOption,
        timeoutOption,
        debugOption,
        strictOption,
        dryRunOption
    };
    command.SetAction(parseResult =>
    {
        var source = parseResult.GetValue(sourceOption);
        return AgentHookForwarder.RunAsync(new AgentHookOptions(
            AgentId: agentId,
            Source: string.IsNullOrWhiteSpace(source) ? agentId : source,
            TimeoutMs: parseResult.GetValue(timeoutOption),
            Debug: parseResult.GetValue(debugOption),
            Strict: parseResult.GetValue(strictOption),
            DryRun: parseResult.GetValue(dryRunOption)));
    });

    return command;
}

static Command CreateHookInstallCommand()
{
    var command = new Command("install", "Install managed hook configuration for supported tools.");
    command.Subcommands.Add(CreateClaudeHookInstallCommand());
    return command;
}

static Command CreateClaudeHookInstallCommand()
{
    var settingsPathOption = new Option<string?>("--settings-path")
    {
        Description = "Claude settings.json path. Defaults to %USERPROFILE%\\.claude\\settings.json."
    };
    var commandOption = new Option<string?>("--command")
    {
        Description = "Hook command to write into Claude settings. Defaults to this Squads CLI."
    };
    var dryRunOption = new Option<bool>("--dry-run")
    {
        Description = "Print the updated settings JSON without writing it."
    };

    var command = new Command("claude", "Install Squads hooks into Claude Code settings.")
    {
        settingsPathOption,
        commandOption,
        dryRunOption
    };
    command.SetAction(parseResult =>
    {
        var dryRun = parseResult.GetValue(dryRunOption);
        var updated = new ClaudeHookInstaller().Install(
            parseResult.GetValue(settingsPathOption),
            parseResult.GetValue(commandOption),
            dryRun);
        Console.WriteLine(dryRun ? updated : "Claude hooks installed.");
        return 0;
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
        Description = "Query the running local monitor."
    };
    var timeoutOption = new Option<int>("--timeout-ms")
    {
        Description = "Local monitor query timeout in milliseconds.",
        DefaultValueFactory = _ => AgentHookOptions.DefaultTimeoutMs
    };
    timeoutOption.Validators.Add(result =>
    {
        var timeoutMs = result.GetValueOrDefault<int>();
        if (timeoutMs is < 100 or > 30_000)
        {
            result.AddError("--timeout-ms must be between 100 and 30000.");
        }
    });

    var command = new Command("sessions", "Print sessions from the running local monitor.")
    {
        allOption,
        liveOption,
        timeoutOption
    };
    command.SetAction(async parseResult =>
    {
        var includeInactive = parseResult.GetValue(allOption);
        var sessions = await new LocalRpcClient(null, TimeSpan.FromMilliseconds(parseResult.GetValue(timeoutOption)))
            .ReadSessionsAsync(includeInactive);
        Console.WriteLine(JsonSerializer.Serialize(sessions, JsonDefaults.Web));
        return 0;
    });

    return command;
}

static Command CreateAgentsCommand()
{
    var timeoutOption = new Option<int>("--timeout-ms")
    {
        Description = "Local monitor query timeout in milliseconds.",
        DefaultValueFactory = _ => AgentHookOptions.DefaultTimeoutMs
    };
    timeoutOption.Validators.Add(result =>
    {
        var timeoutMs = result.GetValueOrDefault<int>();
        if (timeoutMs is < 100 or > 30_000)
        {
            result.AddError("--timeout-ms must be between 100 and 30000.");
        }
    });

    var command = new Command("agents", "Print supported agents from the running local monitor.")
    {
        timeoutOption
    };
    command.SetAction(async parseResult =>
    {
        var agents = await new LocalRpcClient(null, TimeSpan.FromMilliseconds(parseResult.GetValue(timeoutOption)))
            .ReadAgentsAsync();
        Console.WriteLine(JsonSerializer.Serialize(agents, JsonDefaults.Web));
        return 0;
    });

    return command;
}

static Command CreateJumpCommand()
{
    var agentIdArgument = new Argument<string>("agentId")
    {
        Description = "Agent id for the session, for example codex."
    };
    var externalSessionIdArgument = new Argument<string>("externalSessionId")
    {
        Description = "Agent-owned session id."
    };
    var timeoutOption = new Option<int>("--timeout-ms")
    {
        Description = "Local monitor command timeout in milliseconds.",
        DefaultValueFactory = _ => AgentHookOptions.DefaultTimeoutMs
    };
    timeoutOption.Validators.Add(result =>
    {
        var timeoutMs = result.GetValueOrDefault<int>();
        if (timeoutMs is < 100 or > 30_000)
        {
            result.AddError("--timeout-ms must be between 100 and 30000.");
        }
    });

    var command = new Command("jump", "Jump to a session's known Location.")
    {
        agentIdArgument,
        externalSessionIdArgument,
        timeoutOption
    };
    command.SetAction(async parseResult =>
    {
        var result = await new LocalRpcClient(null, TimeSpan.FromMilliseconds(parseResult.GetValue(timeoutOption)))
            .ActivateLocationAsync(new SessionKey(
                parseResult.GetValue(agentIdArgument) ?? string.Empty,
                parseResult.GetValue(externalSessionIdArgument) ?? string.Empty));

        Console.WriteLine(JsonSerializer.Serialize(result, JsonDefaults.Web));
        return result.Success ? 0 : 2;
    });

    return command;
}
