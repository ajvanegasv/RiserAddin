using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace RiserAddIn.Contracts;

/// <summary>
///     Structured error codes returned by the Revit IPC Bridge.
/// </summary>
[PublicAPI]
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BridgeErrorCode
{
    None = 0,
    NoDocument = 1,
    ReadOnlyDocument = 2,
    SystemNotFound = 3,
    InvalidPayload = 4,
    TransactionFailed = 5,
    ExecutionTimeout = 6,
    InternalError = 99
}
