using JetBrains.Annotations;

namespace RiserAddIn.Core.Domain.Geometry;

/// <summary>
///     Represents an immutable three-dimensional point in decimal feet.
/// </summary>
public readonly record struct Point3D(double X, double Y, double Z)
{
    /// <summary>
    ///     Gets the origin point (0, 0, 0).
    /// </summary>
    public static Point3D Zero => new(0.0, 0.0, 0.0);

    /// <summary>
    ///     Computes the three-dimensional Euclidean distance to another point.
    /// </summary>
    [Pure]
    public double DistanceTo(Point3D other)
    {
        var deltaX = other.X - X;
        var deltaY = other.Y - Y;
        var deltaZ = other.Z - Z;
        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY + deltaZ * deltaZ);
    }

    /// <summary>
    ///     Computes the two-dimensional horizontal distance in the XY plane to another point.
    /// </summary>
    [Pure]
    public double HorizontalDistanceTo(Point3D other)
    {
        var deltaX = other.X - X;
        var deltaY = other.Y - Y;
        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    /// <summary>
    ///     Computes the absolute vertical distance along the Z axis to another point.
    /// </summary>
    [Pure]
    public double VerticalDistanceTo(Point3D other)
    {
        return Math.Abs(other.Z - Z);
    }
}
