using System.IO;
using System.Text.Json;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.McpServer.Protocol;
using RiserAddIn.McpServer.Services;
using Xunit;

namespace RiserAddIn.Tests;

/// <summary>
///     Unit tests for MCP Server protocol, tools dispatching, and fixture mode backend.
/// </summary>
public sealed class McpServerTests
{
    private static readonly string FixturePath = Path.Combine(
        AppContext.BaseDirectory,
        "Fixtures",
        "mep_system_sample.json");

    [Fact]
    public void FixtureBackendService_InspectMepSystems_ShouldReturnLightweightSummary()
    {
        var service = new FixtureBackendService(FixturePath);

        var summary = service.InspectMepSystems();

        Assert.NotNull(summary);
        Assert.NotEmpty(summary.Levels);
        Assert.Single(summary.Systems);
        Assert.Equal("AFS-Montante-01", summary.Systems[0].SystemName);
    }

    [Fact]
    public void FixtureBackendService_GetSystemTopology_ShouldReturnRawDump()
    {
        var service = new FixtureBackendService(FixturePath);

        var dump = service.GetSystemTopology("AFS-Montante-01");

        Assert.NotNull(dump);
        Assert.Equal("AFS-Montante-01", dump.SystemName);
        Assert.Equal(10, dump.Segments.Count);
        Assert.Equal(11, dump.Nodes.Count);
    }

    [Fact]
    public void FixtureBackendService_GenerateRiser_ShouldComputeDeterministic2DLayout()
    {
        var service = new FixtureBackendService(FixturePath);
        var options = new RiserGenerationOptionsDto(
            SystemIdOrName: "AFS-Montante-01",
            DraftingViewName: "Vista Riser Fixture Test",
            ViewScale: 50,
            DrawLevelLines: true);

        var result = service.GenerateRiser(options);

        Assert.NotNull(result);
        Assert.Equal("Fixture (Offline Simulation)", result.Mode);
        Assert.Equal("AFS-Montante-01", result.SystemName);
        Assert.Equal(4, result.MainRiserSegmentCount);
        Assert.Equal(6, result.BranchSegmentCount);
        Assert.Equal(14, result.AnnotationCount);
        Assert.Equal(4, result.LevelLineCount);
        Assert.Equal(10, result.TotalPipeLinesCount);
    }

    [Fact]
    public async Task McpJsonRpcServer_InitializeAndToolsList_ShouldReturnProtocolAndThreeTools()
    {
        var fixtureService = new FixtureBackendService(FixturePath);

        var input = string.Join("\n",
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{}}""") + "\n";

        using var reader = new StringReader(input);
        using var writer = new StringWriter();

        var server = new McpJsonRpcServer(fixtureBackend: fixtureService, reader: reader, writer: writer);
        await server.RunAsync();

        var lines = writer.ToString().Trim().Split('\n');
        Assert.Equal(2, lines.Length);

        // Verify initialize response
        using var initDoc = JsonDocument.Parse(lines[0]);
        Assert.Equal(1, initDoc.RootElement.GetProperty("id").GetInt32());
        var serverInfo = initDoc.RootElement.GetProperty("result").GetProperty("serverInfo");
        Assert.Equal("RiserAddIn.McpServer", serverInfo.GetProperty("name").GetString());

        // Verify tools/list response
        using var toolsDoc = JsonDocument.Parse(lines[1]);
        Assert.Equal(2, toolsDoc.RootElement.GetProperty("id").GetInt32());
        var tools = toolsDoc.RootElement.GetProperty("result").GetProperty("tools").EnumerateArray().ToList();
        Assert.Equal(3, tools.Count);

        var toolNames = tools.Select(t => t.GetProperty("name").GetString()).ToList();
        Assert.Contains("inspect_mep_systems", toolNames);
        Assert.Contains("get_system_topology", toolNames);
        Assert.Contains("generate_riser", toolNames);
    }

    [Fact]
    public async Task McpJsonRpcServer_NotificationsWithoutId_ShouldProduceZeroOutput()
    {
        var fixtureService = new FixtureBackendService(FixturePath);

        // notifications/initialized has no id property
        var input = """{"jsonrpc":"2.0","method":"notifications/initialized"}""" + "\n";

        using var reader = new StringReader(input);
        using var writer = new StringWriter();

        var server = new McpJsonRpcServer(fixtureBackend: fixtureService, reader: reader, writer: writer);
        await server.RunAsync();

        Assert.Empty(writer.ToString().Trim());
    }

    [Fact]
    public async Task McpJsonRpcServer_ToolsCall_InspectMepSystems_ShouldReturnStandardEnvelope()
    {
        var fixtureService = new FixtureBackendService(FixturePath);

        var input = """{"jsonrpc":"2.0","id":10,"method":"tools/call","params":{"name":"inspect_mep_systems","arguments":{}}}""" + "\n";

        using var reader = new StringReader(input);
        using var writer = new StringWriter();

        var server = new McpJsonRpcServer(fixtureBackend: fixtureService, reader: reader, writer: writer);
        await server.RunAsync();

        var output = writer.ToString().Trim();
        using var doc = JsonDocument.Parse(output);

        Assert.Equal(10, doc.RootElement.GetProperty("id").GetInt32());
        var result = doc.RootElement.GetProperty("result");
        Assert.False(result.GetProperty("isError").GetBoolean());

        var contentArray = result.GetProperty("content").EnumerateArray().ToList();
        Assert.Single(contentArray);
        Assert.Equal("text", contentArray[0].GetProperty("type").GetString());

        var summaryText = contentArray[0].GetProperty("text").GetString();
        Assert.NotNull(summaryText);
        Assert.Contains("AFS-Montante-01", summaryText);
    }

    [Fact]
    public async Task McpJsonRpcServer_ToolsCall_GenerateRiser_ShouldReturnLayoutResult()
    {
        var fixtureService = new FixtureBackendService(FixturePath);

        var input = """{"jsonrpc":"2.0","id":20,"method":"tools/call","params":{"name":"generate_riser","arguments":{"systemIdOrName":"AFS-Montante-01","draftingViewName":"Riser Esquema MCP"}}}""" + "\n";

        using var reader = new StringReader(input);
        using var writer = new StringWriter();

        var server = new McpJsonRpcServer(fixtureBackend: fixtureService, reader: reader, writer: writer);
        await server.RunAsync();

        var output = writer.ToString().Trim();
        using var doc = JsonDocument.Parse(output);

        Assert.Equal(20, doc.RootElement.GetProperty("id").GetInt32());
        var result = doc.RootElement.GetProperty("result");
        Assert.False(result.GetProperty("isError").GetBoolean());

        var text = result.GetProperty("content")[0].GetProperty("text").GetString();
        Assert.NotNull(text);
        Assert.Contains("Riser Esquema MCP", text);
        Assert.Contains("Fixture (Offline Simulation)", text);
    }
}
