using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Application.Interfaces;
using RiserAddIn.Core.Application.UseCases;
using RiserAddIn.Core.Domain.Algorithms;
using RiserAddIn.Core.Domain.Models;
using RiserAddIn.Tests.Fixtures;
using Xunit;

namespace RiserAddIn.Tests;

/// <summary>
///     Unit tests verifying 3D-to-2D MEP graph extraction, main riser detection, and schematic 2D layout generation on Linux without Revit API.
/// </summary>
public sealed class LayoutEngineTests
{
    [Fact]
    public void DeserializeSampleFixture_ShouldBuildValidMepGraph()
    {
        var graph = MepFixtureLoader.LoadSampleGraph();

        Assert.Equal("AFS-Montante-01", graph.SystemName);
        Assert.Equal(MepSystemCategory.DomesticColdWater, graph.Category);
        Assert.Equal(4, graph.Levels.Count);
        Assert.Equal(11, graph.Nodes.Count);
        Assert.Equal(10, graph.Segments.Count);

        var teeNodeN03 = graph.GetNode("N03");
        Assert.Equal(MepNodeType.Tee, teeNodeN03.NodeType);
        Assert.Equal(3, graph.GetConnectedSegments("N03").Count);
    }

    [Fact]
    public void RiserDetector_ShouldIdentifyMainVerticalRiser_IgnoringShortFixtureDrops()
    {
        var graph = MepFixtureLoader.LoadSampleGraph();
        var detector = new RiserDetector();

        var detectedRiser = detector.DetectMainRiser(graph);

        // The main riser is at (15.5, -8.2) spanning Z = 0.0 ft to Z = 33.0 ft across 4 vertical segments.
        // The short fixture drop SEG_DROP_L1 at X = 24.5 (2.0 ft span) must be ignored as the main column.
        Assert.Equal(15.5, detectedRiser.PlanPosition.X, precision: 3);
        Assert.Equal(-8.2, detectedRiser.PlanPosition.Y, precision: 3);
        Assert.Equal(0.0, detectedRiser.MinElevationFeet, precision: 3);
        Assert.Equal(33.0, detectedRiser.MaxElevationFeet, precision: 3);
        Assert.Equal(33.0, detectedRiser.TotalVerticalSpanFeet, precision: 3);

        var riserSegmentIds = detectedRiser.OrderedSegments.Select(segment => segment.Id).ToList();
        Assert.Equal(
            ["SEG_RISER_01", "SEG_RISER_02", "SEG_RISER_03", "SEG_RISER_04"],
            riserSegmentIds);
        Assert.DoesNotContain("SEG_DROP_L1", riserSegmentIds);
    }

    [Fact]
    public void SchematicLayoutEngine_ShouldPlaceMainRiserAtXZero_AndPreserveVerticalElevations()
    {
        var graph = MepFixtureLoader.LoadSampleGraph();
        var engine = new SchematicLayoutEngine();

        var diagram = engine.GenerateLayout(graph);

        var mainRiserLines = diagram.MainRiserLines;
        Assert.Equal(4, mainRiserLines.Count);

        foreach (var riserLine in mainRiserLines)
        {
            Assert.Equal(0.0, riserLine.Start.X, precision: 4);
            Assert.Equal(0.0, riserLine.End.X, precision: 4);
            Assert.True(riserLine.IsVertical());
        }

        Assert.Equal(0.0, mainRiserLines[0].Start.Y, precision: 3);
        Assert.Equal(3.0, mainRiserLines[0].End.Y, precision: 3);
        Assert.Equal(3.0, mainRiserLines[1].Start.Y, precision: 3);
        Assert.Equal(13.0, mainRiserLines[1].End.Y, precision: 3);
        Assert.Equal(13.0, mainRiserLines[2].Start.Y, precision: 3);
        Assert.Equal(23.0, mainRiserLines[2].End.Y, precision: 3);
        Assert.Equal(23.0, mainRiserLines[3].Start.Y, precision: 3);
        Assert.Equal(33.0, mainRiserLines[3].End.Y, precision: 3);
    }

    [Fact]
    public void SchematicLayoutEngine_ShouldProjectHorizontalBranchesOrthogonallyAtBranchElevation()
    {
        var graph = MepFixtureLoader.LoadSampleGraph();
        var engine = new SchematicLayoutEngine();

        var diagram = engine.GenerateLayout(graph);

        var branchLinesById = diagram.BranchLines.ToDictionary(line => line.SegmentId);

        // Floor branches L1, L2, L3, L4 must start at X = 0 and project horizontally to X > 0 at their respective Z elevations
        var branchL1 = branchLinesById["SEG_BRANCH_L1"];
        Assert.Equal(0.0, branchL1.Start.X, precision: 3);
        Assert.Equal(3.0, branchL1.Start.Y, precision: 3);
        Assert.Equal(3.0, branchL1.End.Y, precision: 3);
        Assert.True(branchL1.End.X > 0.0);
        Assert.True(branchL1.IsHorizontal());

        var branchL2 = branchLinesById["SEG_BRANCH_L2"];
        Assert.Equal(0.0, branchL2.Start.X, precision: 3);
        Assert.Equal(13.0, branchL2.Start.Y, precision: 3);
        Assert.Equal(13.0, branchL2.End.Y, precision: 3);
        Assert.True(branchL2.End.X > 0.0);
        Assert.True(branchL2.IsHorizontal());

        // Branch L3 was oriented along the Y axis in 3D (deltaY = +10 ft) and must still be flattened orthogonally along +X in 2D
        var branchL3 = branchLinesById["SEG_BRANCH_L3"];
        Assert.Equal(0.0, branchL3.Start.X, precision: 3);
        Assert.Equal(23.0, branchL3.Start.Y, precision: 3);
        Assert.Equal(10.0, branchL3.End.X, precision: 3);
        Assert.Equal(23.0, branchL3.End.Y, precision: 3);
        Assert.True(branchL3.IsHorizontal());

        // Secondary fixture drop on L1 starts at the end of SEG_BRANCH_L1 and drops vertically to Y = 1.0 ft
        var dropL1 = branchLinesById["SEG_DROP_L1"];
        Assert.Equal(branchL1.End.X, dropL1.Start.X, precision: 3);
        Assert.Equal(3.0, dropL1.Start.Y, precision: 3);
        Assert.Equal(1.0, dropL1.End.Y, precision: 3);
        Assert.True(dropL1.IsVertical());
    }

    [Fact]
    public void SchematicLayoutEngine_ShouldGenerateDiameterAnnotationsForAllPipeSegments()
    {
        var graph = MepFixtureLoader.LoadSampleGraph();
        var engine = new SchematicLayoutEngine();

        var diagram = engine.GenerateLayout(graph);

        var pipeAnnotations = diagram.Annotations
            .Where(annotation => !annotation.SegmentId.StartsWith("LEVEL_", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(graph.Segments.Count, pipeAnnotations.Count);
        Assert.Contains(pipeAnnotations, ann => ann.SegmentId == "SEG_RISER_01" && ann.Text == "Ø 2\"");
        Assert.Contains(pipeAnnotations, ann => ann.SegmentId == "SEG_RISER_03" && ann.Text == "Ø 1 1/2\"");
        Assert.Contains(pipeAnnotations, ann => ann.SegmentId == "SEG_BRANCH_L3" && ann.Text == "Ø 3/4\"");
        Assert.Contains(pipeAnnotations, ann => ann.SegmentId == "SEG_DROP_L1" && ann.Text == "Ø 1/2\"");
    }

    [Fact]
    public void GenerateRiserUseCase_ShouldOrchestrateExtractionLayoutAndDrawing_WithoutRevit()
    {
        var fakeExtractor = new FixtureMepExtractor();
        var layoutEngine = new SchematicLayoutEngine();
        var spyDrawer = new InMemoryRiserDrawer();
        var useCase = new GenerateRiserUseCase(fakeExtractor, layoutEngine, spyDrawer);

        var options = new RiserGenerationOptionsDto(
            SystemIdOrName: "AFS-Montante-01",
            DraftingViewName: "Esquema Agua Fría Test",
            ViewScale: 50,
            DrawLevelLines: true);

        var result = useCase.Execute(options);

        Assert.Equal("AFS-Montante-01", result.SystemName);
        Assert.Equal("Esquema Agua Fría Test", result.DraftingViewName);
        Assert.Equal(4, result.MainRiserSegmentCount);
        Assert.Equal(6, result.BranchSegmentCount);
        Assert.Equal(14, result.AnnotationCount); // 10 pipe annotations + 4 level labels
        Assert.NotNull(spyDrawer.LastRenderedDiagram);
        Assert.Equal(4, spyDrawer.LastRenderedDiagram!.LevelReferenceLines.Count);
    }

    [Fact]
    public void RiserDetector_ShouldDetectAllVerticalSections_WhenOffsetByElbows()
    {
        var graph = MepFixtureLoader.LoadSampleGraph("mep_system_with_offset.json");
        var detector = new RiserDetector();

        var detectedRiser = detector.DetectMainRiser(graph);

        Assert.Equal(0.0, detectedRiser.MinElevationFeet, precision: 3);
        Assert.Equal(33.0, detectedRiser.MaxElevationFeet, precision: 3);
        Assert.Equal(33.0, detectedRiser.TotalVerticalSpanFeet, precision: 3);

        var riserSegmentIds = detectedRiser.OrderedSegments.Select(segment => segment.Id).ToList();
        Assert.Equal(
            ["SEG_RISER_01", "SEG_RISER_02", "SEG_RISER_03", "SEG_RISER_04", "SEG_RISER_05"],
            riserSegmentIds);

        var offsetSegmentIds = detectedRiser.OffsetSegments.Select(segment => segment.Id).ToList();
        Assert.Equal(["SEG_OFFSET_JOG"], offsetSegmentIds);
    }

    [Fact]
    public void SchematicLayoutEngine_ShouldRenderContinuousRiserWithOffsetJog()
    {
        var graph = MepFixtureLoader.LoadSampleGraph("mep_system_with_offset.json");
        var engine = new SchematicLayoutEngine();

        var diagram = engine.GenerateLayout(graph);

        // All 5 vertical riser segments must be drawn as MainRiserLines (not just the first vertical segment)
        Assert.Equal(5, diagram.MainRiserLines.Count);

        // Total pipe lines must match all 11 segments in the MEP system
        Assert.Equal(11, diagram.PipeLines.Count);

        var linesById = diagram.PipeLines.ToDictionary(line => line.SegmentId);

        // Lower vertical stack is at X = 0.0
        Assert.Equal(0.0, linesById["SEG_RISER_01"].Start.X, precision: 3);
        Assert.Equal(0.0, linesById["SEG_RISER_02"].End.X, precision: 3);

        // Offset jog transitions horizontally at Z = 10.0 from X = 0.0 to X = 4.0
        var offsetLine = linesById["SEG_OFFSET_JOG"];
        Assert.Equal(0.0, offsetLine.Start.X, precision: 3);
        Assert.Equal(10.0, offsetLine.Start.Y, precision: 3);
        Assert.Equal(4.0, offsetLine.End.X, precision: 3);
        Assert.Equal(10.0, offsetLine.End.Y, precision: 3);

        // Upper vertical stack continues at X = 4.0 from Z = 10.0 to Z = 33.0
        Assert.Equal(4.0, linesById["SEG_RISER_03"].Start.X, precision: 3);
        Assert.Equal(4.0, linesById["SEG_RISER_04"].Start.X, precision: 3);
        Assert.Equal(4.0, linesById["SEG_RISER_05"].End.X, precision: 3);
        Assert.Equal(33.0, linesById["SEG_RISER_05"].End.Y, precision: 3);
    }

    private sealed class FixtureMepExtractor : IMepExtractor
    {
        public IReadOnlyList<MepSystemSummaryDto> GetAvailableColdWaterSystems() =>
            [new MepSystemSummaryDto("410250", "AFS-Montante-01", 10)];

        public ProjectMepSummaryDto GetProjectSummary() =>
            ProjectMepSummaryDto.FromDumps([MepFixtureLoader.LoadRawDump()]);

        public RawMepSystemDump ExtractSystem(string systemIdOrName) =>
            MepFixtureLoader.LoadRawDump();

        public RawMepSystemDump ExtractSystems(IReadOnlyList<string> systemIdsOrNames) =>
            MepFixtureLoader.LoadRawDump();

        public RawMepSystemDump? TryExtractFromCurrentSelection() =>
            MepFixtureLoader.LoadRawDump();
    }

    private sealed class InMemoryRiserDrawer : IRiserDrawer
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
