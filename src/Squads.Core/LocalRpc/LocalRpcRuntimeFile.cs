using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Squads.Core.Contracts.Json;

namespace Squads.Core.LocalRpc;

public static class LocalRpcRuntimeFile
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Squads",
        "monitor.json");

    public static LocalRpcRuntimeInfo Create(string url)
    {
        return new LocalRpcRuntimeInfo(
            ProtocolVersion: LocalRpcRuntimeInfo.CurrentProtocolVersion,
            Pid: Environment.ProcessId,
            ServerId: Guid.NewGuid(),
            Url: url,
            AuthToken: CreateToken(),
            StartedAt: DateTimeOffset.UtcNow);
    }

    public static LocalRpcRuntimeInfo? Read(string? path = null)
    {
        var resolvedPath = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
        if (!File.Exists(resolvedPath))
        {
            return null;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(resolvedPath));
        return document.RootElement.Deserialize<LocalRpcRuntimeInfo>(JsonDefaults.Web);
    }

    public static bool IsProcessAlive(LocalRpcRuntimeInfo runtime)
    {
        try
        {
            using var process = Process.GetProcessById(runtime.Pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    internal static void Write(LocalRpcRuntimeInfo runtime, string? path = null)
    {
        var resolvedPath = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
        var directory = Path.GetDirectoryName(resolvedPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = $"{resolvedPath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(runtime, JsonDefaults.Web));
        if (File.Exists(resolvedPath))
        {
            File.Replace(tempPath, resolvedPath, null);
        }
        else
        {
            File.Move(tempPath, resolvedPath);
        }
    }

    internal static void Delete(LocalRpcRuntimeInfo runtime, string? path = null)
    {
        var resolvedPath = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
        try
        {
            var current = Read(resolvedPath);
            if (current?.ServerId == runtime.ServerId)
            {
                File.Delete(resolvedPath);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string CreateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
