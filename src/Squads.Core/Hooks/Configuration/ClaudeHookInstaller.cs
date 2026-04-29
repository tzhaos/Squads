using System.Text.Json;
using System.Text.Json.Nodes;
using System.Reflection;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Hooks.Configuration;

public sealed class ClaudeHookInstaller
{
    private static readonly JsonSerializerOptions SettingsJson = new(JsonDefaults.Web)
    {
        WriteIndented = true
    };

    private static readonly HookRegistration[] Registrations =
    [
        new("UserPromptSubmit", null, null),
        new("PreToolUse", "*", null),
        new("PostToolUse", "*", null),
        new("PermissionRequest", "*", 86_400),
        new("Notification", "*", null),
        new("Stop", null, null),
        new("SubagentStop", null, null),
        new("SessionStart", null, null),
        new("SessionEnd", null, null),
        new("PreCompact", "auto", null),
        new("PreCompact", "manual", null)
    ];

    public string Install(string? settingsPath, string? commandOverride, bool dryRun)
    {
        var path = string.IsNullOrWhiteSpace(settingsPath)
            ? DefaultSettingsPath()
            : settingsPath;
        var command = string.IsNullOrWhiteSpace(commandOverride)
            ? DefaultCommand()
            : commandOverride;

        var root = ReadSettings(path);
        var hooks = GetOrCreateObject(root, "hooks");
        foreach (var group in Registrations.GroupBy(registration => registration.EventName))
        {
            InstallRegistrations(hooks, group.Key, group, command);
        }

        var json = root.ToJsonString(SettingsJson);
        if (!dryRun)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, json);
        }

        return json;
    }

    private static JsonObject ReadSettings(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        var document = JsonNode.Parse(File.ReadAllText(path));
        return document as JsonObject ?? [];
    }

    private static JsonObject GetOrCreateObject(JsonObject root, string propertyName)
    {
        if (root[propertyName] is JsonObject existing)
        {
            return existing;
        }

        var created = new JsonObject();
        root[propertyName] = created;
        return created;
    }

    private static void InstallRegistrations(
        JsonObject hooks,
        string eventName,
        IEnumerable<HookRegistration> registrations,
        string command)
    {
        var existing = hooks[eventName] as JsonArray ?? [];
        var filtered = new JsonArray();
        foreach (var entry in existing)
        {
            if (entry is not null && !IsSquadsHook(entry))
            {
                filtered.Add(entry.DeepClone());
            }
        }

        foreach (var registration in registrations)
        {
            filtered.Add(CreateHook(registration, command));
        }

        hooks[eventName] = filtered;
    }

    private static JsonObject CreateHook(HookRegistration registration, string command)
    {
        var commandBody = new JsonObject
        {
            ["type"] = "command",
            ["command"] = command
        };
        if (registration.TimeoutSeconds is { } timeout)
        {
            commandBody["timeout"] = timeout;
        }

        var hookBody = new JsonObject
        {
            ["hooks"] = new JsonArray(commandBody)
        };
        if (registration.Matcher is not null)
        {
            hookBody["matcher"] = registration.Matcher;
        }

        return hookBody;
    }

    private static bool IsSquadsHook(JsonNode entry)
    {
        if (entry is not JsonObject hookBody || hookBody["hooks"] is not JsonArray commands)
        {
            return false;
        }

        return commands
            .OfType<JsonObject>()
            .Select(command => command["command"]?.GetValue<string>())
            .Where(command => !string.IsNullOrWhiteSpace(command))
            .Cast<string>()
            .Any(command => command.Contains("squads", StringComparison.OrdinalIgnoreCase)
                && command.Contains("hook", StringComparison.OrdinalIgnoreCase)
                && command.Contains("claude", StringComparison.OrdinalIgnoreCase));
    }

    private static string DefaultSettingsPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".claude",
            "settings.json");
    }

    private static string DefaultCommand()
    {
        var dotnet = Environment.ProcessPath;
        var assembly = Assembly.GetEntryAssembly()?.Location;
        if (!string.IsNullOrWhiteSpace(dotnet)
            && dotnet.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(assembly))
        {
            return $"{Quote(dotnet)} {Quote(assembly)} hook claude";
        }

        return "squads hook claude";
    }

    private static string Quote(string value)
    {
        return value.Contains(' ', StringComparison.Ordinal)
            ? $"\"{value}\""
            : value;
    }

    private sealed record HookRegistration(
        string EventName,
        string? Matcher,
        int? TimeoutSeconds);
}
