using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Domain.Algorithms;

/// <summary>
///     Defines layout parameters for 2D schematic riser generation.
/// </summary>
public sealed record LayoutConfiguration(
    double RiserXCoordinateFeet = 0.0,
    double BranchScaleFactor = 1.0,
    double MinimumBranchSegmentLengthFeet = 3.0,
    double AnnotationOffsetFeet = 0.6,
    bool GenerateLevelReferenceLines = true,
    double LevelLineHalfSpanFeet = 15.0,
    IReadOnlyDictionary<string, string>? CustomLevelNames = null,
    IReadOnlyDictionary<string, string>? CustomColumnLabels = null,
    IReadOnlyDictionary<string, string>? CustomEquipmentLabels = null,
    ColumnSortOrder ColumnSortOrder = ColumnSortOrder.Default);

/// <summary>
///     Calculates an orthogonal 2D schematic layout from a 3D MEP piping graph.
/// </summary>
public interface ILayoutEngine
{
    /// <summary>
    ///     Projects the 3D MEP graph into a 2D schematic diagram with the main riser at X = 0
    ///     and horizontal floor branches aligned to their vertical elevations.
    /// </summary>
    SchematicDiagram2D GenerateLayout(MepGraph graph, LayoutConfiguration? configuration = null);
}
