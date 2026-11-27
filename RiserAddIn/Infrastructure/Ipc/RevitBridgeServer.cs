using System.IO;
using System.IO.Pipes;
using JetBrains.Annotations;
using RiserAddIn.Contracts;

namespace RiserAddIn.Infrastructure.Ipc;

/// <summary>
///     Lightweight, native NamedPipe IPC server embedded in RiserAddIn.
///     Accepts incoming command requests from out-of-process tools (e.g. McpServer)
///     and safely executes them via <see cref="RevitBridgeHandler"/>.
/// </summary>
[PublicAPI]
public sealed class RevitBridgeServer : IDisposable
{
    private readonly RevitBridgeHandler _handler;
    private readonly string _pipeName;
    private readonly int _timeoutMilliseconds;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _listenerTask;
    private bool _isDisposed;

    public RevitBridgeServer(
        RevitBridgeHandler? handler = null,
        string pipeName = BridgeConstants.DefaultPipeName,
        int timeoutMilliseconds = BridgeConstants.DefaultTimeoutMilliseconds)
    {
        _handler = handler ?? new RevitBridgeHandler();
        _pipeName = pipeName;
        _timeoutMilliseconds = timeoutMilliseconds;
    }

    /// <summary>
    ///     Gets whether the server is currently listening for connections.
    /// </summary>
    public bool IsRunning => _cancellationTokenSource is not null && !_cancellationTokenSource.IsCancellationRequested;

    /// <summary>
    ///     Starts the background listening loop without blocking the calling thread.
    ///     Fails gracefully if the pipe cannot be created (e.g. port collision or another Revit instance).
    /// </summary>
    public void Start()
    {
        if (IsRunning)
        {
            return;
        }

        try
        {
            _cancellationTokenSource = new CancellationTokenSource();
            _listenerTask = Task.Run(() => ListenLoopAsync(_cancellationTokenSource.Token));
        }
        catch (Exception exception)
        {
            // Do not crash Revit on startup
            System.Diagnostics.Debug.WriteLine($"[RiserAddIn.BridgeServer] Failed to start listener: {exception.Message}");
        }
    }

    /// <summary>
    ///     Gracefully stops the server and closes all active connections.
    /// </summary>
    public void Stop()
    {
        if (_cancellationTokenSource is null)
        {
            return;
        }

        try
        {
            _cancellationTokenSource.Cancel();
        }
        catch
        {
            // Ignore cancellation disposal exceptions
        }
        finally
        {
            _cancellationTokenSource.Dispose();
            _cancellationTokenSource = null;
        }
    }

    private async Task ListenLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            NamedPipeServerStream? serverStream = null;
            try
            {
                serverStream = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

#if NET8_0_OR_GREATER
                await serverStream.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
#else
                await Task.Factory.FromAsync(
                    serverStream.BeginWaitForConnection,
                    serverStream.EndWaitForConnection,
                    null).ConfigureAwait(false);
#endif

                if (cancellationToken.IsCancellationRequested)
                {
                    serverStream.Dispose();
                    break;
                }

                // Process client connection on background task and immediately continue listening for other clients
                var clientStream = serverStream;
                _ = Task.Run(() => HandleClientAsync(clientStream, cancellationToken), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                serverStream?.Dispose();
                break;
            }
            catch (Exception exception)
            {
                serverStream?.Dispose();
                System.Diagnostics.Debug.WriteLine($"[RiserAddIn.BridgeServer] Pipe connection error: {exception.Message}");
                // Brief throttle before retrying on error to avoid hot loop
                try
                {
                    await Task.Delay(500, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream stream, CancellationToken cancellationToken)
    {
        using (stream)
        {
            while (!cancellationToken.IsCancellationRequested && stream.IsConnected)
            {
                try
                {
                    var request = await BridgeMessageFraming.ReadMessageAsync<BridgeRequest>(stream, cancellationToken).ConfigureAwait(false);
                    if (request is null)
                    {
                        break;
                    }

                    var response = await _handler.HandleRequestAsync(request, _timeoutMilliseconds, cancellationToken).ConfigureAwait(false);
                    await BridgeMessageFraming.WriteMessageAsync(stream, response, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (IOException)
                {
                    // Client disconnected
                    break;
                }
                catch (Exception exception)
                {
                    System.Diagnostics.Debug.WriteLine($"[RiserAddIn.BridgeServer] Client processing error: {exception.Message}");
                    break;
                }
            }
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Stop();
    }
}
