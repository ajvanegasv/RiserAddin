using System.Text.Json;
using Autodesk.Revit.UI;
using Nice3point.Revit.Toolkit.External;
using RiserAddIn.Contracts;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Application.UseCases;
using RiserAddIn.Core.Domain.Algorithms;
using RiserAddIn.Infrastructure.Adapters;

namespace RiserAddIn.Infrastructure.Ipc;

/// <summary>
///     Dispatches incoming IPC requests to the Revit main thread via Nice3point External Events with explicit timeout handling.
/// </summary>
public sealed class RevitBridgeHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private readonly AsyncRequestExternalEvent<BridgeRequest, BridgeResponse> _externalEvent;

    public RevitBridgeHandler()
    {
        _externalEvent = new AsyncRequestExternalEvent<BridgeRequest, BridgeResponse>(ExecuteOnRevitThread);
    }

    /// <summary>
    ///     Handles an IPC request by raising a Revit ExternalEvent and awaiting its completion with a timeout.
    /// </summary>
    public async Task<BridgeResponse> HandleRequestAsync(
        BridgeRequest request,
        int timeoutMilliseconds = BridgeConstants.DefaultTimeoutMilliseconds,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return BridgeResponse.Error(string.Empty, BridgeErrorCode.InvalidPayload, "Request cannot be null.");
        }

        try
        {
            var raiseTask = _externalEvent.RaiseAsync(request);
            using var timeoutCts = new CancellationTokenSource(timeoutMilliseconds);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            var completedTask = await Task.WhenAny(raiseTask, Task.Delay(timeoutMilliseconds, linkedCts.Token)).ConfigureAwait(false);

            if (completedTask == raiseTask)
            {
                return await raiseTask.ConfigureAwait(false);
            }

            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.ExecutionTimeout,
                $"Revit API did not respond within {timeoutMilliseconds}ms. Revit may be busy with a modal dialog or active command.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return BridgeResponse.Error(request.Id, BridgeErrorCode.ExecutionTimeout, "Request execution cancelled.");
        }
        catch (Exception exception)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InternalError,
                $"Unexpected bridge dispatch error: {exception.Message}");
        }
    }

    private static BridgeResponse ExecuteOnRevitThread(UIApplication application, BridgeRequest request)
    {
        var uiDocument = application?.ActiveUIDocument;
        if (uiDocument is null || uiDocument.Document is null)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.NoDocument,
                "No active document is open in Revit.");
        }

        try
        {
            switch (request.Command)
            {
                case BridgeConstants.Commands.InspectProject:
                    return HandleInspectProject(uiDocument, request);

                case BridgeConstants.Commands.GetSystemTopology:
                    return HandleGetSystemTopology(uiDocument, request);

                case BridgeConstants.Commands.GenerateRiser:
                    return HandleGenerateRiser(uiDocument, request);

                default:
                    return BridgeResponse.Error(
                        request.Id,
                        BridgeErrorCode.InvalidPayload,
                        $"Unknown bridge command '{request.Command}'.");
            }
        }
        catch (Exception exception)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InternalError,
                $"Error executing command '{request.Command}' on Revit thread: {exception.Message}");
        }
    }

    private static BridgeResponse HandleInspectProject(UIDocument uiDocument, BridgeRequest request)
    {
        var extractor = new RevitMepExtractor(uiDocument);
        var summary = extractor.GetProjectSummary();
        var dataJson = JsonSerializer.Serialize(summary, JsonOptions);
        return BridgeResponse.Ok(request.Id, dataJson);
    }

    private static BridgeResponse HandleGetSystemTopology(UIDocument uiDocument, BridgeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PayloadJson))
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InvalidPayload,
                "Payload is required for GetSystemTopology (systemIdOrName).");
        }

        string systemIdOrName;
        try
        {
            using var doc = JsonDocument.Parse(request.PayloadJson!);
            if (doc.RootElement.ValueKind == JsonValueKind.String)
            {
                systemIdOrName = doc.RootElement.GetString() ?? string.Empty;
            }
            else if (doc.RootElement.TryGetProperty("systemIdOrName", out var prop))
            {
                systemIdOrName = prop.GetString() ?? string.Empty;
            }
            else
            {
                systemIdOrName = request.PayloadJson!.Trim('\"');
            }
        }
        catch
        {
            systemIdOrName = request.PayloadJson!.Trim('\"');
        }

        if (string.IsNullOrWhiteSpace(systemIdOrName))
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InvalidPayload,
                "System identifier or name cannot be empty.");
        }

        try
        {
            var extractor = new RevitMepExtractor(uiDocument);
            var dump = extractor.ExtractSystem(systemIdOrName);
            var dataJson = JsonSerializer.Serialize(dump, JsonOptions);
            return BridgeResponse.Ok(request.Id, dataJson);
        }
        catch (InvalidOperationException ex)
        {
            return BridgeResponse.Error(request.Id, BridgeErrorCode.SystemNotFound, ex.Message);
        }
    }

    private static BridgeResponse HandleGenerateRiser(UIDocument uiDocument, BridgeRequest request)
    {
        if (uiDocument.Document.IsReadOnly)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.ReadOnlyDocument,
                "The active Revit document is read-only. Cannot generate drafting views.");
        }

        if (string.IsNullOrWhiteSpace(request.PayloadJson))
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InvalidPayload,
                "Payload is required for GenerateRiser.");
        }

        RiserGenerationOptionsDto options;
        RawMepSystemDump? syntheticDump = null;

        try
        {
            using var doc = JsonDocument.Parse(request.PayloadJson!);
            if (doc.RootElement.TryGetProperty("options", out var optionsElement))
            {
                options = JsonSerializer.Deserialize<RiserGenerationOptionsDto>(optionsElement.GetRawText(), JsonOptions)!;
                if (doc.RootElement.TryGetProperty("syntheticDump", out var synthElement) && synthElement.ValueKind == JsonValueKind.Object)
                {
                    syntheticDump = JsonSerializer.Deserialize<RawMepSystemDump>(synthElement.GetRawText(), JsonOptions);
                }
            }
            else
            {
                options = JsonSerializer.Deserialize<RiserGenerationOptionsDto>(request.PayloadJson!, JsonOptions)!;
            }
        }
        catch (Exception ex)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.InvalidPayload,
                $"Failed to deserialize generation options: {ex.Message}");
        }

        try
        {
            var extractor = new RevitMepExtractor(uiDocument);
            var layoutEngine = new SchematicLayoutEngine(new RiserDetector());
            var drawer = new RevitRiserDrawer(uiDocument);
            var useCase = new GenerateRiserUseCase(extractor, layoutEngine, drawer);

            var result = useCase.Execute(options, syntheticDump);
            var dataJson = JsonSerializer.Serialize(result, JsonOptions);
            return BridgeResponse.Ok(request.Id, dataJson);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not found"))
        {
            return BridgeResponse.Error(request.Id, BridgeErrorCode.SystemNotFound, ex.Message);
        }
        catch (Exception ex)
        {
            return BridgeResponse.Error(
                request.Id,
                BridgeErrorCode.TransactionFailed,
                $"Failed to generate riser in Revit: {ex.Message}");
        }
    }
}
