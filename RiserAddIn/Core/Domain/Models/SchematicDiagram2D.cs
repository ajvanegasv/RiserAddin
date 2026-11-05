using RiserAddIn.Core.Domain.Geometry;

namespace RiserAddIn.Core.Domain.Models;

/// <summary>
///     Represents the calculated 2D schematic riser diagram ready to be rendered in a drafting view.
/// </summary>
public sealed record SchematicDiagram2D(
    string SystemName,
    IReadOnlyList<Line2D> PipeLines,
    IReadOnlyList<Line2D> LevelReferenceLines,
    IReadOnlyList<TextAnnotation2D> Annotations)
{
    /// <summary>
    ///     Gets all 2D lines belonging to the main vertical riser column.
    /// </summary>
    public IReadOnlyList<Line2D> MainRiserLines =>
        PipeLines.Where(line => line.IsMainRiser).ToList();

    /// <summary>
    ///     Gets all 2D lines belonging to horizontal or secondary branches.
    /// </summary>
    public IReadOnlyList<Line2D> BranchLines =>
        PipeLines.Where(line => !line.IsMainRiser).ToList();
}
