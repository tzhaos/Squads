using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Squads.Desktop.Island.Models;

public sealed class IslandSession : INotifyPropertyChanged
{
    private string id = string.Empty;
    private string agentId = string.Empty;
    private string externalSessionId = string.Empty;
    private string title = string.Empty;
    private string? projectName;
    private string? currentAction;
    private AgentKind agent;
    private string host = string.Empty;
    private SessionStatus status;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id
    {
        get => id;
        set => SetField(ref id, value);
    }

    public string AgentId
    {
        get => agentId;
        set => SetField(ref agentId, value);
    }

    public string ExternalSessionId
    {
        get => externalSessionId;
        set => SetField(ref externalSessionId, value);
    }

    public string Title
    {
        get => title;
        set => SetField(ref title, value);
    }

    public string? ProjectName
    {
        get => projectName;
        set => SetField(ref projectName, value);
    }

    public string? CurrentAction
    {
        get => currentAction;
        set
        {
            if (SetField(ref currentAction, value))
            {
                OnPropertyChanged(nameof(CurrentActionText));
            }
        }
    }

    public string CurrentActionText => string.IsNullOrWhiteSpace(CurrentAction)
        ? string.Empty
        : CurrentAction.Replace("`", string.Empty, StringComparison.Ordinal);

    public AgentKind Agent
    {
        get => agent;
        set => SetField(ref agent, value);
    }

    public string Host
    {
        get => host;
        set => SetField(ref host, value);
    }

    public SessionStatus Status
    {
        get => status;
        set
        {
            if (SetField(ref status, value))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string StatusText => Status switch
    {
        SessionStatus.NeedsYou => "Needs You",
        SessionStatus.Running => "Running",
        SessionStatus.Idle => "Idle",
        SessionStatus.Done => "Done",
        SessionStatus.Issues => "Issues",
        _ => Status.ToString()
    };

    public void CopyFrom(IslandSession source)
    {
        AgentId = source.AgentId;
        ExternalSessionId = source.ExternalSessionId;
        Title = source.Title;
        ProjectName = source.ProjectName;
        CurrentAction = source.CurrentAction;
        Agent = source.Agent;
        Host = source.Host;
        Status = source.Status;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged(string? propertyName)
    {
        if (propertyName is not null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
