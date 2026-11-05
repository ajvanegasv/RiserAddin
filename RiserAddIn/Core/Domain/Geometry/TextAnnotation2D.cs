namespace RiserAddIn.Core.Domain.Geometry;

/// <summary>
///     Represents a two-dimensional text annotation placed on the schematic diagram.
/// </summary>
public sealed record TextAnnotation2D(
    Point2D Position,
    string Text,
    string SegmentId);
