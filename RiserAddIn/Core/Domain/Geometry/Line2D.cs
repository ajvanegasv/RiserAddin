using JetBrains.Annotations;

namespace RiserAddIn.Core.Domain.Geometry;

/// <summary>
///     Represents a two-dimensional schematic line segment ready to be drawn in a drafting view.
/// </summary>
public sealed record Line2D(
    Point2D Start,
    Point2D End,
    string SegmentId,
    bool IsMainRiser)
{
    /// <summary>
    ///     Gets the Euclidean length of the 2D line segment in decimal feet.
    /// </summary>
    public double Length => Start.DistanceTo(End);

    /// <summary>
    ///     Gets the geometric midpoint of the 2D line segment.
    /// </summary>
    public Point2D Midpoint => Start.MidpointTo(End);

    /// <summary>
    ///     Gets a value indicating whether the line is strictly vertical within the specified tolerance.
    /// </summary>
    [Pure]
    public bool IsVertical(double tolerance = 1e-4) => Math.Abs(End.X - Start.X) <= tolerance && Math.Abs(End.Y - Start.Y) > tolerance;

    /// <summary>
    ///     Gets a value indicating whether the line is strictly horizontal within the specified tolerance.
    /// </summary>
    [Pure]
    public bool IsHorizontal(double tolerance = 1e-4) => Math.Abs(End.Y - Start.Y) <= tolerance && Math.Abs(End.X - Start.X) > tolerance;
}
