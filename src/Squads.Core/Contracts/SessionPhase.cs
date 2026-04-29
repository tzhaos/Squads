namespace Squads.Core.Contracts;

public enum SessionPhase
{
    Idle,
    Processing,
    WaitingForApproval,
    WaitingForInput,
    Compacting,
    Ended
}
