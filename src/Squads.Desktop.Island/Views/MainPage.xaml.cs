using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.Web.WebView2.Core;
using Squads.Desktop.Island.Models;
using Squads.Desktop.Island.Services;

namespace Squads.Desktop.Island.Views;

public sealed partial class MainPage : Page
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IslandSessionService sessionService = new();
    private readonly DispatcherQueueTimer refreshTimer;
    private readonly DispatcherQueueTimer outsideClickTimer;
    private readonly Dictionary<string, IslandSession> currentSessionModels = [];
    private IReadOnlyList<IslandSessionDto> currentSessions = [];
    private IslandVisualState state = IslandVisualState.Collapsed;
    private bool isRefreshing;
    private bool webReady;

    public MainPage()
    {
        InitializeComponent();

        refreshTimer = DispatcherQueue.CreateTimer();
        refreshTimer.Interval = TimeSpan.FromSeconds(2);
        refreshTimer.Tick += async (_, _) => await RefreshSessionsAsync();

        outsideClickTimer = DispatcherQueue.CreateTimer();
        outsideClickTimer.Interval = TimeSpan.FromMilliseconds(30);
        outsideClickTimer.Tick += OnOutsideClickTimerTick;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public void CollapseFromOutside()
    {
        if (state == IslandVisualState.Collapsed)
        {
            return;
        }

        state = IslandVisualState.Collapsed;
        ((App)Application.Current).ResizeIslandWindow(400, 48);
        PostToWeb(new { type = "island:collapse" });
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ((App)Application.Current).SetHostRasterizationScale(XamlRoot?.RasterizationScale ?? 1);
        ((App)Application.Current).ResizeIslandWindow(400, 48);
        await InitializeWebViewAsync();
        await RefreshSessionsAsync();
        refreshTimer.Start();
        outsideClickTimer.Start();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        refreshTimer.Stop();
        outsideClickTimer.Stop();

        if (IslandWebView.CoreWebView2 is not null)
        {
            IslandWebView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
            IslandWebView.CoreWebView2.NavigationCompleted -= OnNavigationCompleted;
            IslandWebView.CoreWebView2.ContextMenuRequested -= OnContextMenuRequested;
        }
    }

    private async Task InitializeWebViewAsync()
    {
        IslandWebView.DefaultBackgroundColor = Windows.UI.Color.FromArgb(255, 5, 5, 5);
        await IslandWebView.EnsureCoreWebView2Async();
        IslandWebView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
        IslandWebView.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
        IslandWebView.CoreWebView2.ContextMenuRequested += OnContextMenuRequested;
        IslandWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
        IslandWebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
        IslandWebView.CoreWebView2.Settings.IsStatusBarEnabled = false;

        var webRoot = Path.Combine(AppContext.BaseDirectory, "WebApp");
        var indexPath = Path.Combine(webRoot, "index.html");
        if (!File.Exists(indexPath))
        {
            throw new FileNotFoundException("Island WebApp build output was not found.", indexPath);
        }

        IslandWebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "squads-island.local",
            webRoot,
            CoreWebView2HostResourceAccessKind.Allow);
        IslandWebView.CoreWebView2.Navigate("https://squads-island.local/index.html");
    }

    private void OnContextMenuRequested(
        CoreWebView2 sender,
        CoreWebView2ContextMenuRequestedEventArgs args)
    {
        args.Handled = true;
    }

    private void OnNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        webReady = args.IsSuccess;
        SendSessionsToWeb();
    }

    private async Task RefreshSessionsAsync()
    {
        if (isRefreshing)
        {
            return;
        }

        isRefreshing = true;
        try
        {
            IReadOnlyList<IslandSession> latest;
            try
            {
                latest = await sessionService.ReadActiveSessionsAsync();
            }
            catch (InvalidOperationException)
            {
                latest = [];
            }
            catch (TimeoutException)
            {
                latest = [];
            }
            catch (IOException)
            {
                latest = [];
            }
            catch (System.Net.WebSockets.WebSocketException)
            {
                latest = [];
            }

            currentSessionModels.Clear();
            foreach (var session in latest)
            {
                currentSessionModels[session.Id] = session;
            }

            currentSessions = latest.Select(MapSession).ToArray();
            var hasSessions = currentSessions.Count > 0;
            ((App)Application.Current).SetIslandWindowVisible(hasSessions);
            if (!hasSessions)
            {
                state = IslandVisualState.Collapsed;
                ((App)Application.Current).ResizeIslandWindow(400, 48);
            }

            SendSessionsToWeb();
        }
        finally
        {
            isRefreshing = false;
        }
    }

    private void OnWebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        WebMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<WebMessage>(args.WebMessageAsJson, JsonOptions);
        }
        catch (JsonException)
        {
            return;
        }

        if (message is null || string.IsNullOrWhiteSpace(message.Type))
        {
            return;
        }

        switch (message.Type)
        {
            case "web:ready":
                webReady = true;
                SendSessionsToWeb();
                break;
            case "island:stateChanged":
                ApplyWebState(message);
                break;
            case "session:activate":
                _ = ActivateSessionAsync(message.Id);
                break;
        }
    }

    private void ApplyWebState(WebMessage message)
    {
        if (!Enum.TryParse<IslandVisualState>(message.State, ignoreCase: true, out var nextState))
        {
            return;
        }

        state = nextState;
        var width = message.Width > 0 ? message.Width : 400;
        var height = message.Height > 0 ? message.Height : 48;
        ((App)Application.Current).ResizeIslandWindow(width, height);
    }

    private async Task ActivateSessionAsync(string? id)
    {
        if (id is null || !currentSessionModels.TryGetValue(id, out var session))
        {
            return;
        }

        try
        {
            await sessionService.ActivateAsync(session);
        }
        catch (InvalidOperationException)
        {
        }
        catch (TimeoutException)
        {
        }
        catch (IOException)
        {
        }
        catch (System.Net.WebSockets.WebSocketException)
        {
        }
    }

    private void SendSessionsToWeb()
    {
        if (!webReady || IslandWebView.CoreWebView2 is null)
        {
            return;
        }

        PostToWeb(new
        {
            type = "sessions:update",
            sessions = currentSessions
        });
    }

    private void PostToWeb(object payload)
    {
        if (IslandWebView.CoreWebView2 is null)
        {
            return;
        }

        IslandWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(payload, JsonOptions));
    }

    private void OnOutsideClickTimerTick(DispatcherQueueTimer sender, object args)
    {
        var app = (App)Application.Current;
        if (state == IslandVisualState.Expanded
            && app.IsPointerPressedOutsideIslandWindow())
        {
            CollapseFromOutside();
        }
        else if (state == IslandVisualState.Hover && !app.IsPointerInsideIslandWindow())
        {
            CollapseFromOutside();
        }
        else if (state == IslandVisualState.Collapsed
            && currentSessions.Count > 0
            && app.IsPointerInsideIslandWindow())
        {
            state = IslandVisualState.Hover;
            PostToWeb(new { type = "island:hover" });
        }
    }

    private static IslandSessionDto MapSession(IslandSession session)
    {
        return new IslandSessionDto(
            session.Id,
            session.Title,
            session.CurrentActionText,
            MapAgent(session.Agent),
            session.Host,
            session.StatusText);
    }

    private static string MapAgent(AgentKind agent)
    {
        return agent switch
        {
            AgentKind.Codex => "Codex",
            AgentKind.ClaudeCode => "Claude Code",
            AgentKind.GeminiCli => "Gemini CLI",
            AgentKind.Cursor => "Cursor",
            AgentKind.Qoder => "Qoder",
            AgentKind.OpenCode => "OpenCode",
            _ => agent.ToString()
        };
    }

    private sealed record IslandSessionDto(
        string Id,
        string Title,
        string CurrentAction,
        string Agent,
        string Host,
        string Status);

    private sealed record WebMessage(
        string Type,
        string? State,
        double Width,
        double Height,
        string? Id);

    private enum IslandVisualState
    {
        Collapsed,
        Hover,
        Expanded
    }
}
