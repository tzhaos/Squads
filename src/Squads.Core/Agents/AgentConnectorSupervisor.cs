using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Squads.Core.Agents;

internal sealed class AgentConnectorSupervisor(
    IEnumerable<IAgentConnector> connectors,
    ILogger<AgentConnectorSupervisor> logger) : BackgroundService
{
    private readonly IAgentConnector[] connectors = connectors.ToArray();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        foreach (var connector in connectors)
        {
            await connector.StartAsync(stoppingToken);
            logger.LogDebug("Started agent connector {ConnectorId}", connector.ConnectorId);
        }

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var connector in connectors.Reverse())
        {
            await connector.StopAsync(cancellationToken);
            logger.LogDebug("Stopped agent connector {ConnectorId}", connector.ConnectorId);
        }

        await base.StopAsync(cancellationToken);
    }
}
