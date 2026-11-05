using JetBrains.Annotations;
using RiserAddIn.Core.Domain.Geometry;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Domain.Algorithms;

/// <summary>
///     Represents the detected main vertical riser column within an MEP piping graph.
/// </summary>
public sealed record DetectedRiserColumn(
    Point2D PlanPosition,
    double MinElevationFeet,
    double MaxElevationFeet,
    IReadOnlyList<MepSegment> OrderedSegments,
    ISet<string> RiserNodeIds)
{
    /// <summary>
    ///     Gets the total vertical span of the riser column in decimal feet.
    /// </summary>
    public double TotalVerticalSpanFeet => MaxElevationFeet - MinElevationFeet;
}

/// <summary>
///     Identifies the primary vertical riser stack (Z-axis column) from a 3D MEP graph.
/// </summary>
public sealed class RiserDetector
{
    private readonly double _verticalHorizontalToleranceFeet;
    private readonly double _minimumVerticalSegmentLengthFeet;
    private readonly double _columnCollinearityToleranceFeet;

    public RiserDetector(
        double verticalHorizontalToleranceFeet = 0.05,
        double minimumVerticalSegmentLengthFeet = 0.5,
        double columnCollinearityToleranceFeet = 0.25)
    {
        if (verticalHorizontalToleranceFeet <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(verticalHorizontalToleranceFeet));
        }

        if (minimumVerticalSegmentLengthFeet <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumVerticalSegmentLengthFeet));
        }

        if (columnCollinearityToleranceFeet <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columnCollinearityToleranceFeet));
        }

        _verticalHorizontalToleranceFeet = verticalHorizontalToleranceFeet;
        _minimumVerticalSegmentLengthFeet = minimumVerticalSegmentLengthFeet;
        _columnCollinearityToleranceFeet = columnCollinearityToleranceFeet;
    }

    /// <summary>
    ///     Finds the main vertical riser stack in the provided MEP graph.
    /// </summary>
    [Pure]
    public DetectedRiserColumn DetectMainRiser(MepGraph graph)
    {
        if (graph is null)
        {
            throw new ArgumentNullException(nameof(graph));
        }

        var verticalCandidates = new List<VerticalCandidate>();

        foreach (var segment in graph.Segments)
        {
            var startNode = graph.GetNode(segment.StartNodeId);
            var endNode = graph.GetNode(segment.EndNodeId);

            var orientation = segment.GetOrientation(
                startNode.Position,
                endNode.Position,
                _verticalHorizontalToleranceFeet,
                _minimumVerticalSegmentLengthFeet);

            if (orientation != SegmentOrientation.Vertical)
            {
                continue;
            }

            var planCenter = new Point2D(
                (startNode.Position.X + endNode.Position.X) * 0.5,
                (startNode.Position.Y + endNode.Position.Y) * 0.5);

            var minZ = Math.Min(startNode.Position.Z, endNode.Position.Z);
            var maxZ = Math.Max(startNode.Position.Z, endNode.Position.Z);

            verticalCandidates.Add(new VerticalCandidate(segment, planCenter, minZ, maxZ));
        }

        if (verticalCandidates.Count == 0)
        {
            throw new InvalidOperationException(
                $"No vertical riser segments were found in MEP system '{graph.SystemName}'.");
        }

        var clusters = GroupByCollinearPlanPosition(verticalCandidates);

        var mainCluster = clusters
            .OrderByDescending(cluster => cluster.Sum(item => item.MaxZ - item.MinZ))
            .ThenByDescending(cluster => cluster.Max(item => item.Segment.DiameterFeet))
            .First();

        var orderedSegments = mainCluster
            .OrderBy(item => item.MinZ)
            .Select(item => item.Segment)
            .ToList();

        var riserNodeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var segment in orderedSegments)
        {
            riserNodeIds.Add(segment.StartNodeId);
            riserNodeIds.Add(segment.EndNodeId);
        }

        var averagePlanX = mainCluster.Average(item => item.PlanCenter.X);
        var averagePlanY = mainCluster.Average(item => item.PlanCenter.Y);
        var minElevation = mainCluster.Min(item => item.MinZ);
        var maxElevation = mainCluster.Max(item => item.MaxZ);

        return new DetectedRiserColumn(
            new Point2D(averagePlanX, averagePlanY),
            minElevation,
            maxElevation,
            orderedSegments,
            riserNodeIds);
    }

    private List<List<VerticalCandidate>> GroupByCollinearPlanPosition(List<VerticalCandidate> candidates)
    {
        var clusters = new List<List<VerticalCandidate>>();

        foreach (var candidate in candidates)
        {
            List<VerticalCandidate>? matchingCluster = null;

            foreach (var cluster in clusters)
            {
                var anchor = cluster[0].PlanCenter;
                if (anchor.DistanceTo(candidate.PlanCenter) <= _columnCollinearityToleranceFeet)
                {
                    matchingCluster = cluster;
                    break;
                }
            }

            if (matchingCluster is not null)
            {
                matchingCluster.Add(candidate);
            }
            else
            {
                clusters.Add([candidate]);
            }
        }

        return clusters;
    }

    private readonly record struct VerticalCandidate(
        MepSegment Segment,
        Point2D PlanCenter,
        double MinZ,
        double MaxZ);
}
