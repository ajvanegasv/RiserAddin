using System.Text.Json;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Application.Interfaces;
using RiserAddIn.Core.Application.UseCases;
using RiserAddIn.Core.Domain.Algorithms;
using RiserAddIn.Core.Domain.Models;
using RiserAddIn.Tests.Fixtures;
using Xunit;

namespace RiserAddIn.Tests;

/// <summary>
///     Unit tests for Core contracts, project summaries, segment filtering, overrides, and conceptual mode.
/// </summary>
public sealed class CoreContractsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    [Fact]
    public void ProjectMepSummary_FromDumps_ShouldExtractLevelsSystemsAndWarnings()
    {
        var dump1 = MepFixtureLoader.LoadRawDump("mep_system_sample.json");
        var dump2 = MepFixtureLoader.LoadRawDump("mep_system_with_offset.json");

        // Add a node without level and an unlinked node to verify warning generation
        var dumpWithWarnings = dump1 with
        {
            Nodes =
            [
                .. dump1.Nodes,
                new RawNodeDto("N_UNLEVEL", 10.0, 10.0, 5.0, MepNodeType.Unknown, AssociatedLevelId: null),
                new RawNodeDto("N_ORPHAN", 20.0, 20.0, 10.0, MepNodeType.Unknown, AssociatedLevelId: "LVL_01")
            ]
        };

        var summary = ProjectMepSummaryDto.FromDumps([dumpWithWarnings, dump2]);

        Assert.NotNull(summary);
        Assert.NotEmpty(summary.Levels);
        Assert.Equal(2, summary.Systems.Count);

        var firstSystem = summary.Systems[0];
        Assert.Equal("AFS-Montante-01", firstSystem.SystemName);
        Assert.Equal(MepSystemCategory.DomesticColdWater, firstSystem.Category);
        Assert.Equal(10, firstSystem.PipeCount);
        Assert.Equal(13, firstSystem.NodeCount);

        // Verify warnings exist for nodes without level and disconnected nodes
        Assert.NotEmpty(summary.Warnings);
        Assert.Contains(summary.Warnings, w => w.Contains("sin nivel asociado", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(summary.Warnings, w => w.Contains("desconectado", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RawMepSystemDump_FilterBy_ShouldExcludeSpecifiedSegments_AndPreserveConnectedNodes()
    {
        var rawDump = MepFixtureLoader.LoadRawDump("mep_system_sample.json");
        var originalSegmentCount = rawDump.Segments.Count;

        // SEG_DROP_L1 connects N07 to N08. N08 is a fixture connection with no other segments.
        var filtered = rawDump.FilterBy(excludedSegmentIds: ["SEG_DROP_L1"]);

        Assert.Equal(originalSegmentCount - 1, filtered.Segments.Count);
        Assert.DoesNotContain(filtered.Segments, s => s.Id == "SEG_DROP_L1");

        // Node N08 was only connected to SEG_DROP_L1, so it must be removed
        Assert.DoesNotContain(filtered.Nodes, n => n.Id == "N08");

        // Node N07 was also connected to SEG_BRANCH_L1, so it must still be retained
        Assert.Contains(filtered.Nodes, n => n.Id == "N07");
    }

    [Fact]
    public void RawMepSystemDump_Merge_ShouldCombineMultipleSystems()
    {
        var dump1 = MepFixtureLoader.LoadRawDump("mep_system_sample.json");
        var dump2 = MepFixtureLoader.LoadRawDump("mep_system_with_offset.json");

        var merged = RawMepSystemDump.Merge("AFS-Combined-System", [dump1, dump2]);

        Assert.Equal("AFS-Combined-System", merged.SystemName);
        // Deduplicates shared segments and includes unique offset segment
        Assert.Equal(12, merged.Segments.Count);
        Assert.Contains(merged.Segments, s => s.Id == "SEG_OFFSET_JOG");
        Assert.NotEmpty(merged.Levels);
    }

    [Fact]
    public void GenerateRiserUseCase_WithSyntheticDump_ShouldExecuteWithoutExtractor()
    {
        var dummyExtractor = new ThrowingMepExtractor();
        var layoutEngine = new SchematicLayoutEngine();
        var spyDrawer = new RecordingRiserDrawer();
        var useCase = new GenerateRiserUseCase(dummyExtractor, layoutEngine, spyDrawer);

        var syntheticDump = MepFixtureLoader.LoadRawDump("mep_system_sample.json");

        var options = new RiserGenerationOptionsDto(
            SystemIdOrName: string.Empty, // Left empty to test conceptual fallback
            DraftingViewName: "Conceptual Drafting View",
            ViewScale: 50,
            DrawLevelLines: true);

        var result = useCase.Execute(options, syntheticDump);

        Assert.NotNull(result);
        Assert.Equal(syntheticDump.SystemName, result.SystemName);
        Assert.Equal("Conceptual Drafting View", result.DraftingViewName);
        Assert.True(result.MainRiserSegmentCount > 0);
        Assert.NotNull(spyDrawer.LastRenderedDiagram);
    }

    [Fact]
    public void GenerateRiserUseCase_WithExcludedSegmentsOverride_ShouldFilterBeforeRiserDetector()
    {
        var dummyExtractor = new ThrowingMepExtractor();
        var layoutEngine = new SchematicLayoutEngine();
        var spyDrawer = new RecordingRiserDrawer();
        var useCase = new GenerateRiserUseCase(dummyExtractor, layoutEngine, spyDrawer);

        var syntheticDump = MepFixtureLoader.LoadRawDump("mep_system_sample.json");

        var overrides = new RiserPlanOverridesDto
        {
            ExcludedSegmentIds = ["SEG_DROP_L1", "SEG_BRANCH_L4"]
        };

        var options = new RiserGenerationOptionsDto(
            SystemIdOrName: syntheticDump.SystemName,
            DraftingViewName: "Esquema Con Exclusiones",
            Overrides: overrides);

        var result = useCase.Execute(options, syntheticDump);

        Assert.NotNull(spyDrawer.LastRenderedDiagram);
        var diagram = spyDrawer.LastRenderedDiagram;

        // Excluded segments must not be present in the diagram
        Assert.DoesNotContain(diagram.PipeLines, line => line.SegmentId == "SEG_DROP_L1");
        Assert.DoesNotContain(diagram.PipeLines, line => line.SegmentId == "SEG_BRANCH_L4");
    }

    [Fact]
    public void GenerateRiserUseCase_WithCustomLabels_ShouldApplyOverridesToAnnotations()
    {
        var dummyExtractor = new ThrowingMepExtractor();
        var layoutEngine = new SchematicLayoutEngine();
        var spyDrawer = new RecordingRiserDrawer();
        var useCase = new GenerateRiserUseCase(dummyExtractor, layoutEngine, spyDrawer);

        var syntheticDump = MepFixtureLoader.LoadRawDump("mep_system_sample.json");

        var overrides = new RiserPlanOverridesDto
        {
            CustomLevelNames = new Dictionary<string, string>
            {
                ["LVL_01"] = "PLANTA BAJA COMERCIAL",
                ["LVL_04"] = "AZOTEA TÉCNICA"
            },
            CustomColumnLabels = new Dictionary<string, string>
            {
                ["MAIN_RISER"] = "COLUMNA MONTANTE #1"
            }
        };

        var options = new RiserGenerationOptionsDto(
            SystemIdOrName: syntheticDump.SystemName,
            DraftingViewName: "Esquema Con Nombres Custom",
            Overrides: overrides);

        var result = useCase.Execute(options, syntheticDump);

        Assert.NotNull(spyDrawer.LastRenderedDiagram);
        var annotations = spyDrawer.LastRenderedDiagram.Annotations;

        Assert.Contains(annotations, a => a.Text.StartsWith("PLANTA BAJA COMERCIAL", StringComparison.Ordinal));
        Assert.Contains(annotations, a => a.Text.StartsWith("AZOTEA TÉCNICA", StringComparison.Ordinal));
        Assert.Contains(annotations, a => a.Text == "COLUMNA MONTANTE #1");
    }

    [Fact]
    public void SystemTextJson_Serialization_ShouldRoundtripAllContracts()
    {
        var overrides = new RiserPlanOverridesDto
        {
            ExcludedSegmentIds = ["SEG_1", "SEG_2"],
            CustomLevelNames = new Dictionary<string, string> { ["LVL_1"] = "Piso 1" },
            CustomColumnLabels = new Dictionary<string, string> { ["MAIN_RISER"] = "Montante A" },
            ColumnSortOrder = ColumnSortOrder.LeftToRight
        };

        var options = new RiserGenerationOptionsDto(
            SystemIdOrName: "AFS-01",
            DraftingViewName: "Vista Riser",
            ViewScale: 25,
            DrawLevelLines: true,
            Overrides: overrides);

        var optionsJson = JsonSerializer.Serialize(options, JsonOptions);
        var deserializedOptions = JsonSerializer.Deserialize<RiserGenerationOptionsDto>(optionsJson, JsonOptions);

        Assert.NotNull(deserializedOptions);
        Assert.Equal("AFS-01", deserializedOptions.SystemIdOrName);
        Assert.Equal(25, deserializedOptions.ViewScale);
        Assert.NotNull(deserializedOptions.Overrides);
        Assert.Equal(ColumnSortOrder.LeftToRight, deserializedOptions.Overrides.ColumnSortOrder);
        Assert.Equal(2, deserializedOptions.Overrides.ExcludedSegmentIds?.Count);

        var resultDto = new RiserGenerationResultDto(
            SystemName: "AFS-01",
            DraftingViewName: "Vista Riser",
            MainRiserSegmentCount: 5,
            BranchSegmentCount: 8,
            AnnotationCount: 15,
            Warnings: ["Advertencia menor"]);

        var resultJson = JsonSerializer.Serialize(resultDto, JsonOptions);
        var deserializedResult = JsonSerializer.Deserialize<RiserGenerationResultDto>(resultJson, JsonOptions);

        Assert.NotNull(deserializedResult);
        Assert.Equal("AFS-01", deserializedResult.SystemName);
        Assert.Single(deserializedResult.WarningsList);
    }

    private sealed class ThrowingMepExtractor : IMepExtractor
    {
        public IReadOnlyList<MepSystemSummaryDto> GetAvailableColdWaterSystems() =>
            throw new NotSupportedException("Revit extractor should not be called in conceptual mode.");

        public ProjectMepSummaryDto GetProjectSummary() =>
            throw new NotSupportedException("Revit extractor should not be called in conceptual mode.");

        public RawMepSystemDump ExtractSystem(string systemIdOrName) =>
            throw new NotSupportedException("Revit extractor should not be called in conceptual mode.");

        public RawMepSystemDump ExtractSystems(IReadOnlyList<string> systemIdsOrNames) =>
            throw new NotSupportedException("Revit extractor should not be called in conceptual mode.");

        public RawMepSystemDump? TryExtractFromCurrentSelection() =>
            throw new NotSupportedException("Revit extractor should not be called in conceptual mode.");
    }

    private sealed class RecordingRiserDrawer : IRiserDrawer
    {
        public SchematicDiagram2D? LastRenderedDiagram { get; private set; }
        public RiserGenerationOptionsDto? LastOptions { get; private set; }

        public void DrawSchematic(SchematicDiagram2D diagram, RiserGenerationOptionsDto options)
        {
            LastRenderedDiagram = diagram;
            LastOptions = options;
        }
    }
}
