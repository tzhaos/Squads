using System.Text.Json;
using Squads.Core.Contracts;
using Squads.Core.Contracts.Json;
using Squads.Core.Pipes;

namespace Squads.Core.Tests.Pipes;

public sealed class PipeEnvelopeTests
{
    [Fact]
    public void Create_WrapsPayloadWithProtocolAndMessageType()
    {
        var payload = new SessionKey(AgentIds.Codex, "session-1");

        var envelope = PipeEnvelope.Create(PipeMessageTypes.SessionLocationQuery, payload);
        var json = JsonSerializer.Serialize(envelope, JsonDefaults.Web);

        using var document = JsonDocument.Parse(json);
        Assert.Equal("1", document.RootElement.GetProperty("protocolVersion").GetString());
        Assert.Equal("session.location.query", document.RootElement.GetProperty("messageType").GetString());
        Assert.Equal("codex", document.RootElement.GetProperty("payload").GetProperty("agentId").GetString());
        Assert.Equal("session-1", document.RootElement.GetProperty("payload").GetProperty("externalSessionId").GetString());
    }
}
