namespace Squads.Core.Monitor.Codex;

internal static class CodexCommandResolver
{
    public static (string FileName, IReadOnlyList<string> PrefixArguments)? Resolve(string? configuredCommand)
    {
        if (!string.IsNullOrWhiteSpace(configuredCommand))
        {
            return (configuredCommand, []);
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        var extensions = new[] { ".exe", ".cmd", ".bat", ".ps1" };
        foreach (var directory in path.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            foreach (var extension in extensions)
            {
                var candidate = Path.Combine(directory, $"codex{extension}");
                if (!File.Exists(candidate))
                {
                    continue;
                }

                return extension.Equals(".ps1", StringComparison.OrdinalIgnoreCase)
                    ? ("powershell.exe", ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", candidate])
                    : (candidate, []);
            }
        }

        return null;
    }
}
