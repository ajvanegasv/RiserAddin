using JetBrains.Annotations;
using RiserAddIn.Core.Domain.Geometry;

namespace RiserAddIn.Core.Domain.Models;

/// <summary>
///     Represents a directed pipe segment connecting two nodes in the MEP topology.
/// </summary>
public sealed record MepSegment(
    string Id,
    string StartNodeId,
    string EndNodeId,
    double DiameterFeet,
    string DiameterDisplay,
    string SystemName)
{
    /// <summary>
    ///     Determines the spatial orientation of the segment based on its start and end positions.
    /// </summary>
    [Pure]
    public SegmentOrientation GetOrientation(
        Point3D startPosition,
        Point3D endPosition,
        double horizontalToleranceFeet = 0.05,
        double verticalToleranceFeet = 0.05)
    {
        var horizontalDistance = startPosition.HorizontalDistanceTo(endPosition);
        var verticalDistance = startPosition.VerticalDistanceTo(endPosition);

        if (horizontalDistance <= horizontalToleranceFeet && verticalDistance > verticalToleranceFeet)
        {
            return SegmentOrientation.Vertical;
        }

        if (verticalDistance <= verticalToleranceFeet && horizontalDistance > horizontalToleranceFeet)
        {
            return SegmentOrientation.Horizontal;
        }

        return SegmentOrientation.Sloped;
    }
}
