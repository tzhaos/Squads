using System.Text.Json;
using Squads.Core.Contracts.Json;

namespace Squads.Core.Pipes;

public sealed record PipeEnvelope(
    string ProtocolVersion,
    string MessageType,
    JsonElement Payload)
{
    public const string CurrentProtocolVersion = "1";

    public static PipeEnvelope Create<TPayload>(string messageType, TPayload payload)
    {
        return new PipeEnvelope(
            ProtocolVersion: CurrentProtocolVersion,
            MessageType: messageType,
            Payload: JsonSerializer.SerializeToElement(payload, JsonDefaults.Web));
    }
}
