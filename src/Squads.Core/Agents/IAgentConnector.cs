namespace Squads.Core.Agents;

internal interface IAgentConnector
{
    string ConnectorId { get; }

    Task StartAsync(CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
