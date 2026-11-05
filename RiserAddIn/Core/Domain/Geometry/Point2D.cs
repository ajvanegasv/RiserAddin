using JetBrains.Annotations;


namespace RiserAddIn.Core.Domain.Geometry;

/// <summary>
///     Represents an immutable two-dimensional point in schematic drafting coordinates (decimal feet).
/// </summary>
public readonly record struct Point2D(double X, double Y)
{
    /// <summary>
    ///     Gets the origin point (0, 0).
    /// </summary>
    public static Point2D Zero => new(0.0, 0.0);

    /// <summary>
    ///     Computes the two-dimensional Euclidean distance to another point.
    /// </summary>
    [Pure]
    public double DistanceTo(Point2D other)
    {
        var deltaX = other.X - X;
        var deltaY = other.Y - Y;
        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    /// <summary>
    ///     Computes the midpoint between this point and another point.
    /// </summary>
    [Pure]
    public Point2D MidpointTo(Point2D other)
    {
        return new Point2D((X + other.X) * 0.5, (Y + other.Y) * 0.5);
    }
}
