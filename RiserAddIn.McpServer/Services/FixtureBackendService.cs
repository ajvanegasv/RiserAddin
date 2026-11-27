using System.IO;
using System.Text.Json;
using JetBrains.Annotations;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Domain.Algorithms;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.McpServer.Services;

/// <summary>
///     Provides mock MEP backend execution reading from a local JSON fixture without requiring Autodesk Revit.
/// </summary>
[PublicAPI]
public sealed class FixtureBackendService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly RawMepSystemDump _loadedDump;
    private readonly string _fixturePath;

    public FixtureBackendService(string fixturePath)
    {
        if (string.IsNullOrWhiteSpace(fixturePath))
        {
            throw new ArgumentException("Fixture path cannot be null or whitespace.", nameof(fixturePath));
        }

        if (!File.Exists(fixturePath))
        {
            throw new FileNotFoundException($"MEP fixture JSON file was not found at '{fixturePath}'.", fixturePath);
        }

        _fixturePath = Path.GetFullPath(fixturePath);
        var json = File.ReadAllText(_fixturePath);
        _loadedDump = JsonSerializer.Deserialize<RawMepSystemDump>(json, JsonOptions)
                      ?? throw new InvalidOperationException($"Failed to deserialize MEP fixture at '{fixturePath}'.");
    }

    public string FixturePath => _fixturePath;

    public ProjectMepSummaryDto InspectMepSystems()
    {
        return ProjectMepSummaryDto.FromDumps([_loadedDump]);
    }

    public RawMepSystemDump GetSystemTopology(string? systemIdOrName = null)
    {
        return _loadedDump;
    }

    public FixtureGenerationResult GenerateRiser(
        RiserGenerationOptionsDto options,
        RawMepSystemDump? syntheticDump = null)
    {
        var rawDump = syntheticDump ?? _loadedDump;

        var effectiveDump = rawDump;
        if (options.Overrides is not null &&
            (options.Overrides.ExcludedSegmentIds?.Count > 0 || options.Overrides.IncludedSegmentIds?.Count > 0))
        {
            effectiveDump = effectiveDump.FilterBy(
                includedSegmentIds: options.Overrides.IncludedSegmentIds,
                excludedSegmentIds: options.Overrides.ExcludedSegmentIds);
        }

        var graph = effectiveDump.ToDomainGraph();

        var detector = new RiserDetector();
        var layoutEngine = new SchematicLayoutEngine(detector);

        var layoutConfig = new LayoutConfiguration(
            GenerateLevelReferenceLines: options.DrawLevelLines,
            CustomLevelNames: options.Overrides?.CustomLevelNames,
            CustomColumnLabels: options.Overrides?.CustomColumnLabels,
            CustomEquipmentLabels: options.Overrides?.CustomEquipmentLabels,
            ColumnSortOrder: options.Overrides?.ColumnSortOrder ?? ColumnSortOrder.Default);

        var diagram = layoutEngine.GenerateLayout(graph, layoutConfig);

        return new FixtureGenerationResult(
            Mode: "Fixture (Offline Simulation)",
            SystemName: diagram.SystemName,
            DraftingViewName: options.DraftingViewName,
            MainRiserSegmentCount: diagram.MainRiserLines.Count,
            BranchSegmentCount: diagram.BranchLines.Count,
            AnnotationCount: diagram.Annotations.Count,
            LevelLineCount: diagram.LevelReferenceLines.Count,
            TotalPipeLinesCount: diagram.PipeLines.Count);
    }
}

public sealed record FixtureGenerationResult(
    string Mode,
    string SystemName,
    string DraftingViewName,
    int MainRiserSegmentCount,
    int BranchSegmentCount,
    int AnnotationCount,
    int LevelLineCount,
    int TotalPipeLinesCount);
