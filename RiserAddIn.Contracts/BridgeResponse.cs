using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace RiserAddIn.Contracts;

/// <summary>
///     Represents an IPC response returned by RiserAddIn.
/// </summary>
[PublicAPI]
public sealed record BridgeResponse
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("errorCode")]
    public BridgeErrorCode ErrorCode { get; init; } = BridgeErrorCode.None;

    [JsonPropertyName("errorMessage")]
    public string? ErrorMessage { get; init; }

    [JsonPropertyName("dataJson")]
    public string? DataJson { get; init; }

    public static BridgeResponse Ok(string id, string? dataJson = null) =>
        new()
        {
            Id = id,
            Success = true,
            ErrorCode = BridgeErrorCode.None,
            DataJson = dataJson
        };

    public static BridgeResponse Error(string id, BridgeErrorCode errorCode, string message) =>
        new()
        {
            Id = id,
            Success = false,
            ErrorCode = errorCode,
            ErrorMessage = message
        };
}
