using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Squads.Core.Monitor.Codex;

internal sealed class CodexAppServerClient(
    CodexAppServerOptions options,
    ILogger<CodexAppServerClient> logger) : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> pending = new();
    private ClientWebSocket? socket;
    private Process? process;
    private int requestId;

    public event Func<string, JsonElement, Task>? NotificationReceived;

    public async Task<bool> StartAsync(CancellationToken cancellationToken)
    {
        var port = CodexAppServerOptions.ReserveLoopbackPort();
        if (!StartProcess(port))
        {
            return false;
        }

        if (!await WaitUntilReadyAsync(port, cancellationToken))
        {
            logger.LogWarning("Codex app-server did not become ready on port {Port}", port);
            return false;
        }

        var uri = new Uri($"ws://127.0.0.1:{port}");
        for (var attempt = 0; attempt < 20; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            socket = new ClientWebSocket();
            try
            {
                await socket.ConnectAsync(uri, cancellationToken);
                _ = Task.Run(() => ReceiveLoopAsync(cancellationToken), CancellationToken.None);
                await InitializeAsync(cancellationToken);
                return true;
            }
            catch (WebSocketException)
            {
                socket.Dispose();
                socket = null;
                await Task.Delay(250, cancellationToken);
            }
        }

        logger.LogWarning("Unable to connect to Codex app-server on {Uri}", uri);
        return false;
    }

    public Task<JsonElement> ThreadListAsync(CancellationToken cancellationToken)
    {
        return SendRequestAsync(
            "thread/list",
            new
            {
                archived = false,
                limit = 30,
                sourceKinds = new[]
                {
                    "cli",
                    "vscode",
                    "exec",
                    "appServer",
                    "subAgent",
                    "subAgentReview",
                    "subAgentCompact",
                    "subAgentThreadSpawn",
                    "subAgentOther",
                    "unknown"
                },
                sortKey = "updated_at"
            },
            cancellationToken);
    }

    public Task<JsonElement> ThreadReadAsync(string threadId, CancellationToken cancellationToken)
    {
        return SendRequestAsync(
            "thread/read",
            new
            {
                threadId,
                includeTurns = false
            },
            cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (socket is not null)
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await socket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Squads monitor stopped",
                    CancellationToken.None);
            }

            socket.Dispose();
        }

        if (process is { HasExited: false })
        {
            process.Kill(entireProcessTree: true);
        }

        process?.Dispose();
    }

    private bool StartProcess(int port)
    {
        var command = CodexCommandResolver.Resolve(options.Command);
        if (command is null)
        {
            logger.LogWarning("Codex command was not found; app-server connector disabled");
            return false;
        }

        var arguments = command.Value.PrefixArguments
            .Concat(["app-server", "--listen", $"ws://127.0.0.1:{port}"])
            .ToArray();
        var startInfo = new ProcessStartInfo
        {
            FileName = command.Value.FileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        process = Process.Start(startInfo);
        if (process is not null)
        {
            process.OutputDataReceived += (_, args) => LogCodexOutput(args.Data);
            process.ErrorDataReceived += (_, args) => LogCodexOutput(args.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        return process is not null;
    }

    private static async Task<bool> WaitUntilReadyAsync(
        int port,
        CancellationToken cancellationToken)
    {
        using var http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(1)
        };

        var uri = new Uri($"http://127.0.0.1:{port}/readyz");
        for (var attempt = 0; attempt < 40; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var response = await http.GetAsync(uri, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return true;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
            }

            await Task.Delay(250, cancellationToken);
        }

        return false;
    }

    private async Task InitializeAsync(CancellationToken cancellationToken)
    {
        _ = await SendRequestAsync(
            "initialize",
            new
            {
                clientInfo = new
                {
                    name = "Squads",
                    title = "Squads",
                    version = typeof(CodexAppServerClient).Assembly.GetName().Version?.ToString() ?? "0.0.0"
                },
                capabilities = new
                {
                    experimentalApi = true
                }
            },
            cancellationToken);
    }

    private async Task<JsonElement> SendRequestAsync(
        string method,
        object parameters,
        CancellationToken cancellationToken)
    {
        if (socket is null)
        {
            throw new InvalidOperationException("Codex app-server websocket is not connected.");
        }

        var id = Interlocked.Increment(ref requestId).ToString();
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id] = completion;
        var payload = JsonSerializer.Serialize(new
        {
            id,
            method,
            @params = parameters
        });
        await socket.SendAsync(
            Encoding.UTF8.GetBytes(payload),
            WebSocketMessageType.Text,
            endOfMessage: true,
            cancellationToken);

        return await completion.Task.WaitAsync(cancellationToken);
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[1024 * 1024];
        while (!cancellationToken.IsCancellationRequested && socket is { State: WebSocketState.Open })
        {
            using var stream = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer, cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                stream.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            stream.Position = 0;
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            await HandleMessageAsync(document.RootElement.Clone());
        }
    }

    private async Task HandleMessageAsync(JsonElement message)
    {
        if (TryFindString(message, "id") is { } id && pending.TryRemove(id, out var completion))
        {
            if (message.TryGetProperty("result", out var result))
            {
                completion.TrySetResult(result.Clone());
            }
            else
            {
                var errorMessage = message.TryGetProperty("error", out var error)
                    ? error.GetRawText()
                    : "Codex app-server request failed.";
                completion.TrySetException(new InvalidOperationException(errorMessage));
            }

            return;
        }

        var method = TryFindString(message, "method");
        if (method is null)
        {
            return;
        }

        var parameters = message.TryGetProperty("params", out var paramsElement)
            ? paramsElement.Clone()
            : JsonDocument.Parse("{}").RootElement.Clone();
        if (message.TryGetProperty("id", out var requestIdElement))
        {
            await SendUnsupportedServerRequestResponseAsync(requestIdElement);
        }

        if (NotificationReceived is not null)
        {
            await NotificationReceived(method, parameters);
        }
    }

    private async Task SendUnsupportedServerRequestResponseAsync(JsonElement idElement)
    {
        if (socket is null)
        {
            return;
        }

        var payload = JsonSerializer.Serialize(new
        {
            id = idElement.ValueKind == JsonValueKind.String ? idElement.GetString() : idElement.GetRawText(),
            error = new
            {
                code = -32601,
                message = "Squads does not implement Codex command responses yet."
            }
        });
        await socket.SendAsync(
            Encoding.UTF8.GetBytes(payload),
            WebSocketMessageType.Text,
            endOfMessage: true,
            CancellationToken.None);
    }

    private static string? TryFindString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : value.GetRawText();
    }

    private void LogCodexOutput(string? line)
    {
        if (!string.IsNullOrWhiteSpace(line))
        {
            logger.LogDebug("Codex app-server: {Line}", line);
        }
    }
}
