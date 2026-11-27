using System.Text.Json;
using JetBrains.Annotations;
using RiserAddIn.Contracts;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.McpServer.Client;
using RiserAddIn.McpServer.Services;

namespace RiserAddIn.McpServer.Protocol;

/// <summary>
///     High-performance MCP JSON-RPC 2.0 server operating over standard I/O (stdio).
/// </summary>
[PublicAPI]
public sealed class McpJsonRpcServer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private static readonly JsonSerializerOptions IndentedJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly RevitIpcClient? _ipcClient;
    private readonly FixtureBackendService? _fixtureBackend;
    private readonly TextReader _reader;
    private readonly TextWriter _writer;

    public McpJsonRpcServer(
        RevitIpcClient? ipcClient = null,
        FixtureBackendService? fixtureBackend = null,
        TextReader? reader = null,
        TextWriter? writer = null)
    {
        _ipcClient = ipcClient;
        _fixtureBackend = fixtureBackend;
        _reader = reader ?? Console.In;
        _writer = writer ?? Console.Out;
    }

    /// <summary>
    ///     Runs the stdio message loop until standard input closes or cancellation is requested.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        LogInfo("RiserAddIn.McpServer started. Listening on stdio...");
        if (_fixtureBackend is not null)
        {
            LogInfo($"Running in FIXTURE mode with fixture: '{_fixtureBackend.FixturePath}'");
        }
        else
        {
            LogInfo("Running in LIVE mode connecting to Autodesk Revit via NamedPipe.");
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            var line = await _reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                // Standard input EOF reached
                LogInfo("Stdio EOF reached. Shutting down.");
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            JsonRpcRequest? request;
            try
            {
                request = JsonSerializer.Deserialize<JsonRpcRequest>(line, JsonOptions);
            }
            catch (Exception ex)
            {
                LogError($"Failed to parse JSON-RPC line: {ex.Message}");
                continue;
            }

            if (request is null)
            {
                continue;
            }

            // Do not respond to notifications without an id (e.g. notifications/initialized)
            if (request.Id is null)
            {
                LogInfo($"Received notification '{request.Method}', ignoring as per JSON-RPC 2.0.");
                continue;
            }

            var response = await HandleRequestAsync(request).ConfigureAwait(false);
            if (response is not null)
            {
                var responseJson = JsonSerializer.Serialize(response, JsonOptions);
                await _writer.WriteLineAsync(responseJson).ConfigureAwait(false);
                await _writer.FlushAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task<JsonRpcResponse> HandleRequestAsync(JsonRpcRequest request)
    {
        try
        {
            switch (request.Method)
            {
                case "initialize":
                    return HandleInitialize(request);

                case "tools/list":
                    return HandleToolsList(request);

                case "tools/call":
                    return await HandleToolsCallAsync(request).ConfigureAwait(false);

                case "ping":
                    return JsonRpcResponse.Success(request.Id, new { });

                default:
                    LogInfo($"Unknown method requested: '{request.Method}'");
                    return JsonRpcResponse.CreateError(request.Id, -32601, $"Method '{request.Method}' not found.");
            }
        }
        catch (Exception ex)
        {
            LogError($"Error handling method '{request.Method}': {ex.Message}");
            return JsonRpcResponse.CreateError(request.Id, -32603, $"Internal error: {ex.Message}");
        }
    }

    private static JsonRpcResponse HandleInitialize(JsonRpcRequest request)
    {
        var result = new
        {
            protocolVersion = "2024-11-05",
            capabilities = new
            {
                tools = new { }
            },
            serverInfo = new
            {
                name = "RiserAddIn.McpServer",
                version = "1.0.0"
            }
        };

        return JsonRpcResponse.Success(request.Id, result);
    }

    private static JsonRpcResponse HandleToolsList(JsonRpcRequest request)
    {
        var tools = new List<McpToolDefinition>
        {
            new(
                "inspect_mep_systems",
                "Inspects the active Revit BIM model (or active fixture) and returns a lightweight summary of levels, MEP piping systems, and basic topological warnings.",
                new
                {
                    type = "object",
                    properties = new { }
                }),

            new(
                "get_system_topology",
                "Extracts the complete 3D topological dump (nodes, segments, levels, diameters) for a specific MEP piping system.",
                new
                {
                    type = "object",
                    properties = new
                    {
                        systemIdOrName = new
                        {
                            type = "string",
                            description = "The name or ID of the piping system to inspect."
                        }
                    },
                    required = new[] { "systemIdOrName" }
                }),

            new(
                "generate_riser",
                "Calculates the 2D schematic riser layout and executes drafting view generation in Revit (or domain layout calculation in fixture mode). Accepts optional generation overrides and optional synthetic MEP dump.",
                new
                {
                    type = "object",
                    properties = new
                    {
                        systemIdOrName = new
                        {
                            type = "string",
                            description = "The MEP system name or identifier."
                        },
                        draftingViewName = new
                        {
                            type = "string",
                            description = "Desired name for the generated Revit Drafting View. Default is 'Esquema Riser - Agua Fría'."
                        },
                        viewScale = new
                        {
                            type = "integer",
                            description = "View scale (e.g. 50 for 1:50). Default is 50."
                        },
                        drawLevelLines = new
                        {
                            type = "boolean",
                            description = "Whether to draw horizontal level datum reference lines. Default is true."
                        },
                        overrides = new
                        {
                            type = "object",
                            description = "Optional AI overrides (excluded/included segment IDs, custom level/column/equipment labels, column order).",
                            properties = new
                            {
                                excludedSegmentIds = new { type = "array", items = new { type = "string" } },
                                includedSegmentIds = new { type = "array", items = new { type = "string" } },
                                customLevelNames = new { type = "object", additionalProperties = new { type = "string" } },
                                customColumnLabels = new { type = "object", additionalProperties = new { type = "string" } },
                                customEquipmentLabels = new { type = "object", additionalProperties = new { type = "string" } },
                                columnSortOrder = new { type = "string", @enum = new[] { "Default", "LeftToRight", "RightToLeft" } }
                            }
                        },
                        syntheticDump = new
                        {
                            type = "object",
                            description = "Optional synthetic RawMepSystemDump for conceptual generation without 3D model geometry."
                        }
                    }
                })
        };

        return JsonRpcResponse.Success(request.Id, new { tools });
    }

    private async Task<JsonRpcResponse> HandleToolsCallAsync(JsonRpcRequest request)
    {
        if (request.Params is null)
        {
            return JsonRpcResponse.Success(
                request.Id,
                McpToolCallResult.Text("Invalid parameters: params object is missing.", isError: true));
        }

        var paramsElement = request.Params.Value;
        if (!paramsElement.TryGetProperty("name", out var nameElement))
        {
            return JsonRpcResponse.Success(
                request.Id,
                McpToolCallResult.Text("Invalid parameters: 'name' property is required.", isError: true));
        }

        var toolName = nameElement.GetString();
        var argumentsElement = paramsElement.TryGetProperty("arguments", out var args) ? args : default;

        McpToolCallResult toolResult = toolName switch
        {
            "inspect_mep_systems" => await ExecuteInspectMepSystemsAsync().ConfigureAwait(false),
            "get_system_topology" => await ExecuteGetSystemTopologyAsync(argumentsElement).ConfigureAwait(false),
            "generate_riser" => await ExecuteGenerateRiserAsync(argumentsElement).ConfigureAwait(false),
            _ => McpToolCallResult.Text($"Unknown tool: '{toolName}'.", isError: true)
        };

        return JsonRpcResponse.Success(request.Id, toolResult);
    }

    private async Task<McpToolCallResult> ExecuteInspectMepSystemsAsync()
    {
        if (_fixtureBackend is not null)
        {
            var summary = _fixtureBackend.InspectMepSystems();
            var json = JsonSerializer.Serialize(summary, IndentedJsonOptions);
            return McpToolCallResult.Text(json);
        }

        if (_ipcClient is not null)
        {
            var response = await _ipcClient.SendCommandAsync(BridgeConstants.Commands.InspectProject).ConfigureAwait(false);
            if (!response.Success)
            {
                return McpToolCallResult.Text($"Revit Bridge Error [{response.ErrorCode}]: {response.ErrorMessage}", isError: true);
            }

            return McpToolCallResult.Text(response.DataJson ?? "{}");
        }

        return McpToolCallResult.Text("No backend (Revit IPC or Fixture) is available.", isError: true);
    }

    private async Task<McpToolCallResult> ExecuteGetSystemTopologyAsync(JsonElement arguments)
    {
        var systemIdOrName = string.Empty;
        if (arguments.ValueKind == JsonValueKind.Object &&
            arguments.TryGetProperty("systemIdOrName", out var sysElem))
        {
            systemIdOrName = sysElem.GetString() ?? string.Empty;
        }

        if (_fixtureBackend is not null)
        {
            var dump = _fixtureBackend.GetSystemTopology(systemIdOrName);
            var json = JsonSerializer.Serialize(dump, IndentedJsonOptions);
            return McpToolCallResult.Text(json);
        }

        if (_ipcClient is not null)
        {
            var payloadJson = JsonSerializer.Serialize(new { systemIdOrName });
            var response = await _ipcClient.SendCommandAsync(BridgeConstants.Commands.GetSystemTopology, payloadJson).ConfigureAwait(false);
            if (!response.Success)
            {
                return McpToolCallResult.Text($"Revit Bridge Error [{response.ErrorCode}]: {response.ErrorMessage}", isError: true);
            }

            return McpToolCallResult.Text(response.DataJson ?? "{}");
        }

        return McpToolCallResult.Text("No backend (Revit IPC or Fixture) is available.", isError: true);
    }

    private async Task<McpToolCallResult> ExecuteGenerateRiserAsync(JsonElement arguments)
    {
        string systemIdOrName = "AFS-Montante-01";
        string draftingViewName = "Esquema Riser - Agua Fría";
        int viewScale = 50;
        bool drawLevelLines = true;
        RiserPlanOverridesDto? overrides = null;
        RawMepSystemDump? syntheticDump = null;

        if (arguments.ValueKind == JsonValueKind.Object)
        {
            if (arguments.TryGetProperty("systemIdOrName", out var sysElem))
            {
                systemIdOrName = sysElem.GetString() ?? systemIdOrName;
            }

            if (arguments.TryGetProperty("draftingViewName", out var viewElem))
            {
                draftingViewName = viewElem.GetString() ?? draftingViewName;
            }

            if (arguments.TryGetProperty("viewScale", out var scaleElem) && scaleElem.TryGetInt32(out var scaleVal))
            {
                viewScale = scaleVal;
            }

            if (arguments.TryGetProperty("drawLevelLines", out var lvlElem))
            {
                drawLevelLines = lvlElem.GetBoolean();
            }

            if (arguments.TryGetProperty("overrides", out var ovrElem) && ovrElem.ValueKind == JsonValueKind.Object)
            {
                try
                {
                    overrides = JsonSerializer.Deserialize<RiserPlanOverridesDto>(ovrElem.GetRawText(), JsonOptions);
                }
                catch (Exception ex)
                {
                    return McpToolCallResult.Text($"Invalid 'overrides' payload: {ex.Message}", isError: true);
                }
            }

            if (arguments.TryGetProperty("syntheticDump", out var synthElem) && synthElem.ValueKind == JsonValueKind.Object)
            {
                try
                {
                    syntheticDump = JsonSerializer.Deserialize<RawMepSystemDump>(synthElem.GetRawText(), JsonOptions);
                }
                catch (Exception ex)
                {
                    return McpToolCallResult.Text($"Invalid 'syntheticDump' payload: {ex.Message}", isError: true);
                }
            }
        }

        var options = new RiserGenerationOptionsDto(
            systemIdOrName,
            draftingViewName,
            viewScale,
            drawLevelLines,
            overrides);

        if (_fixtureBackend is not null)
        {
            try
            {
                var fixtureResult = _fixtureBackend.GenerateRiser(options, syntheticDump);
                var json = JsonSerializer.Serialize(fixtureResult, IndentedJsonOptions);
                return McpToolCallResult.Text(json);
            }
            catch (Exception ex)
            {
                return McpToolCallResult.Text($"Fixture layout engine error: {ex.Message}", isError: true);
            }
        }

        if (_ipcClient is not null)
        {
            var payload = new
            {
                options,
                syntheticDump
            };

            var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
            var response = await _ipcClient.SendCommandAsync(BridgeConstants.Commands.GenerateRiser, payloadJson).ConfigureAwait(false);
            if (!response.Success)
            {
                return McpToolCallResult.Text($"Revit Bridge Error [{response.ErrorCode}]: {response.ErrorMessage}", isError: true);
            }

            return McpToolCallResult.Text(response.DataJson ?? "{}");
        }

        return McpToolCallResult.Text("No backend (Revit IPC or Fixture) is available.", isError: true);
    }

    private static void LogInfo(string message) =>
        Console.Error.WriteLine($"[INFO] {message}");

    private static void LogError(string message) =>
        Console.Error.WriteLine($"[ERROR] {message}");
}
