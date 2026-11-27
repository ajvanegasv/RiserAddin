using System.IO.Pipes;
using System.Text.Json;
using JetBrains.Annotations;
using RiserAddIn.Contracts;

namespace RiserAddIn.McpServer.Client;

/// <summary>
///     IPC client communicating with RiserAddIn in Revit over a NamedPipe.
/// </summary>
[PublicAPI]
public sealed class RevitIpcClient
{
    private readonly string _pipeName;
    private readonly int _connectTimeoutMilliseconds;

    public RevitIpcClient(
        string pipeName = BridgeConstants.DefaultPipeName,
        int connectTimeoutMilliseconds = 3000)
    {
        _pipeName = pipeName;
        _connectTimeoutMilliseconds = connectTimeoutMilliseconds;
    }

    /// <summary>
    ///     Sends a command request to Revit and awaits the structured response.
    /// </summary>
    public async Task<BridgeResponse> SendCommandAsync(
        string command,
        string? payloadJson = null,
        CancellationToken cancellationToken = default)
    {
        var request = BridgeRequest.Create(command, payloadJson);

        try
        {
            using var clientStream = new NamedPipeClientStream(
                ".",
                _pipeName,
                PipeDirection.InOut,
                PipeOptions.Asynchronous);

            await clientStream.ConnectAsync(_connectTimeoutMilliseconds, cancellationToken).ConfigureAwait(false);

            await BridgeMessageFraming.WriteMessageAsync(clientStream, request, cancellationToken).ConfigureAwait(false);

            var response = await BridgeMessageFraming.ReadMessageAsync<BridgeResponse>(clientStream, cancellationToken).ConfigureAwait(false);

            return response ?? BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InternalError,
                "Received empty response from Revit IPC bridge.");
        }
        catch (TimeoutException)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.ExecutionTimeout,
                $"Could not connect to Revit on pipe '{_pipeName}' within {_connectTimeoutMilliseconds}ms. " +
                "Ensure Autodesk Revit is running with RiserAddIn loaded, or launch McpServer with --fixture <path> for offline mode.");
        }
        catch (IOException ex)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InternalError,
                $"Revit IPC connection error on pipe '{_pipeName}': {ex.Message}");
        }
        catch (Exception ex)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InternalError,
                $"Failed to send command '{command}' to Revit: {ex.Message}");
        }
    }
}
