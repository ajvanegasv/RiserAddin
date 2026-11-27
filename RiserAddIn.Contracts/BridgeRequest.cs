using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace RiserAddIn.Contracts;

/// <summary>
///     Represents an IPC command request sent to RiserAddIn.
/// </summary>
[PublicAPI]
public sealed record BridgeRequest
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("command")]
    public required string Command { get; init; }

    [JsonPropertyName("payloadJson")]
    public string? PayloadJson { get; init; }

    public static BridgeRequest Create(string command, string? payloadJson = null) =>
        new()
        {
            Id = Guid.NewGuid().ToString("N"),
            Command = command,
            PayloadJson = payloadJson
        };
}
