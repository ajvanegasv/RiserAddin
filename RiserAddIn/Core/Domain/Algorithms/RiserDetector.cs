using JetBrains.Annotations;
using RiserAddIn.Core.Domain.Geometry;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Domain.Algorithms;

/// <summary>
///     Represents the detected main vertical riser column within an MEP piping graph,
///     including any offset transition segments between elbows.
/// </summary>
public sealed record DetectedRiserColumn(
    Point2D PlanPosition,
    double MinElevationFeet,
    double MaxElevationFeet,
    IReadOnlyList<MepSegment> OrderedSegments,
    ISet<string> RiserNodeIds,
    IReadOnlyList<MepSegment>? OffsetConnectorSegments = null)
{
    /// <summary>
    ///     Gets the horizontal or sloped transition segments connecting offset vertical riser sections via elbows.
    /// </summary>
    public IReadOnlyList<MepSegment> OffsetSegments => OffsetConnectorSegments ?? [];

    /// <summary>
    ///     Gets the total vertical span of the riser column in decimal feet.
    /// </summary>
    public double TotalVerticalSpanFeet => MaxElevationFeet - MinElevationFeet;
}

/// <summary>
///     Identifies the primary vertical riser stack (Z-axis column) from a 3D MEP graph,
///     supporting continuous riser stacks that contain horizontal or sloped offsets via elbows.
/// </summary>
public sealed class RiserDetector
{
    private const double ElevationOverlapToleranceFeet = 0.25;
    private const int MaxOffsetBridgeSegments = 3;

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

            var bottomNodeId = startNode.Position.Z <= endNode.Position.Z ? segment.StartNodeId : segment.EndNodeId;
            var topNodeId = startNode.Position.Z <= endNode.Position.Z ? segment.EndNodeId : segment.StartNodeId;

            verticalCandidates.Add(new VerticalCandidate(segment, planCenter, minZ, maxZ, bottomNodeId, topNodeId));
        }

        if (verticalCandidates.Count == 0)
        {
            throw new InvalidOperationException(
                $"No vertical riser segments were found in MEP system '{graph.SystemName}'.");
        }

        var collinearGroups = GroupByCollinearPlanPosition(verticalCandidates);
        var verticalColumns = BuildVerticalColumns(collinearGroups);

        // Chain vertical columns that continue the stack across elbow offsets (non-overlapping Z spans)
        var (chainedColumns, offsetBridgeSegments) = FindBestRiserChain(graph, verticalColumns);

        var allVerticalCandidates = chainedColumns
            .SelectMany(col => col.Candidates)
            .OrderBy(item => item.MinZ)
            .ThenBy(item => item.MaxZ)
            .ToList();

        var orderedSegments = allVerticalCandidates
            .Select(item => item.Segment)
            .ToList();

        var riserNodeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var segment in orderedSegments)
        {
            riserNodeIds.Add(segment.StartNodeId);
            riserNodeIds.Add(segment.EndNodeId);
        }

        foreach (var bridgeSegment in offsetBridgeSegments)
        {
            riserNodeIds.Add(bridgeSegment.StartNodeId);
            riserNodeIds.Add(bridgeSegment.EndNodeId);
        }

        var primaryColumn = chainedColumns[0];
        var minElevation = allVerticalCandidates.Min(item => item.MinZ);
        var maxElevation = allVerticalCandidates.Max(item => item.MaxZ);

        return new DetectedRiserColumn(
            primaryColumn.PlanCenter,
            minElevation,
            maxElevation,
            orderedSegments,
            riserNodeIds,
            offsetBridgeSegments);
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

    private static List<VerticalColumnGroup> BuildVerticalColumns(List<List<VerticalCandidate>> rawClusters)
    {
        var columns = new List<VerticalColumnGroup>(rawClusters.Count);

        for (var i = 0; i < rawClusters.Count; i++)
        {
            var ordered = rawClusters[i]
                .OrderBy(c => c.MinZ)
                .ThenBy(c => c.MaxZ)
                .ToList();

            var avgX = ordered.Average(c => c.PlanCenter.X);
            var avgY = ordered.Average(c => c.PlanCenter.Y);
            var minZ = ordered.Min(c => c.MinZ);
            var maxZ = ordered.Max(c => c.MaxZ);
            var totalVerticalLength = ordered.Sum(c => c.MaxZ - c.MinZ);
            var maxDiameter = ordered.Max(c => c.Segment.DiameterFeet);

            var nodeIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in ordered)
            {
                nodeIds.Add(item.Segment.StartNodeId);
                nodeIds.Add(item.Segment.EndNodeId);
            }

            columns.Add(new VerticalColumnGroup(
                i,
                ordered,
                new Point2D(avgX, avgY),
                minZ,
                maxZ,
                totalVerticalLength,
                maxDiameter,
                ordered[0].BottomNodeId,
                ordered[^1].TopNodeId,
                nodeIds));
        }

        return columns;
    }

    private static (List<VerticalColumnGroup> Columns, List<MepSegment> BridgeSegments) FindBestRiserChain(
        MepGraph graph,
        List<VerticalColumnGroup> columns)
    {
        if (columns.Count == 1)
        {
            return ([columns[0]], []);
        }

        var verticalSegmentIds = new HashSet<string>(
            columns.SelectMany(col => col.Candidates.Select(c => c.Segment.Id)),
            StringComparer.Ordinal);

        // Sort columns by ascending MinZ so we can build upward chains via dynamic programming / DAG search
        var sortedColumns = columns
            .OrderBy(col => col.MinZ)
            .ThenByDescending(col => col.TotalVerticalLength)
            .ToList();

        var bestChainForIndex = new List<VerticalColumnGroup>[sortedColumns.Count];
        var bestBridgesForIndex = new List<MepSegment>[sortedColumns.Count];
        var bestScoreForIndex = new double[sortedColumns.Count];

        for (var i = 0; i < sortedColumns.Count; i++)
        {
            var current = sortedColumns[i];
            bestChainForIndex[i] = [current];
            bestBridgesForIndex[i] = [];
            bestScoreForIndex[i] = current.TotalVerticalLength;

            for (var prev = 0; prev < i; prev++)
            {
                var lowerChain = bestChainForIndex[prev];
                var lastLowerColumn = lowerChain[^1];

                // To be a continuation of the riser stack (and not a parallel fixture drop at the same floor),
                // the upper column must start at or above the top of the lower column (within tolerance).
                if (current.MinZ < lastLowerColumn.MaxZ - ElevationOverlapToleranceFeet)
                {
                    continue;
                }

                // Check if there is a short non-vertical bridge path connecting the top of lastLowerColumn
                // to the bottom of current column (e.g. elbow -> horizontal offset pipe -> elbow)
                var bridge = TryFindOffsetBridgePath(
                    graph,
                    lastLowerColumn,
                    current,
                    verticalSegmentIds);

                if (bridge is null)
                {
                    continue;
                }

                // Avoid mistaking a tiny terminal fixture drop at the top floor for a riser continuation
                // if the lower column continues straight or if the diameter drops drastically to a fixture tail
                if (!IsPlausibleRiserContinuation(graph, lastLowerColumn, current, bridge))
                {
                    continue;
                }

                var candidateScore = bestScoreForIndex[prev] + current.TotalVerticalLength;
                if (candidateScore > bestScoreForIndex[i])
                {
                    bestScoreForIndex[i] = candidateScore;
                    bestChainForIndex[i] = [.. lowerChain, current];
                    bestBridgesForIndex[i] = [.. bestBridgesForIndex[prev], .. bridge];
                }
            }
        }

        var bestIndex = 0;
        for (var i = 1; i < sortedColumns.Count; i++)
        {
            var scoreDiff = bestScoreForIndex[i] - bestScoreForIndex[bestIndex];
            if (scoreDiff > 1e-4 ||
                (Math.Abs(scoreDiff) <= 1e-4 &&
                 sortedColumns[i].MaxDiameterFeet > sortedColumns[bestIndex].MaxDiameterFeet))
            {
                bestIndex = i;
            }
        }

        return (bestChainForIndex[bestIndex], bestBridgesForIndex[bestIndex]);
    }

    private static bool IsPlausibleRiserContinuation(
        MepGraph graph,
        VerticalColumnGroup lowerColumn,
        VerticalColumnGroup upperColumn,
        List<MepSegment> bridgeSegments)
    {
        // A riser offset goes UP from lowerColumn.TopNodeId via an elbow/bridge into upperColumn.BottomNodeId.
        // If upperColumn has only a single short segment terminating in a FixtureConnection, it is a fixture riser/drop, not the main stack.
        var upperTopNode = graph.GetNode(upperColumn.TopNodeId);
        if (upperColumn.Candidates.Count == 1 &&
            upperTopNode.NodeType == MepNodeType.FixtureConnection &&
            upperColumn.TotalVerticalLength <= 3.0)
        {
            return false;
        }

        return bridgeSegments.Count <= MaxOffsetBridgeSegments;
    }

    private static List<MepSegment>? TryFindOffsetBridgePath(
        MepGraph graph,
        VerticalColumnGroup lowerColumn,
        VerticalColumnGroup upperColumn,
        HashSet<string> allVerticalSegmentIds)
    {
        // Search from nodes near the top of lowerColumn to nodes near the bottom of upperColumn
        var startNodeId = lowerColumn.TopNodeId;
        var targetNodeId = upperColumn.BottomNodeId;

        if (string.Equals(startNodeId, targetNodeId, StringComparison.Ordinal))
        {
            return [];
        }

        var queue = new Queue<(string CurrentNodeId, List<MepSegment> Path)>();
        var visitedNodes = new HashSet<string>(StringComparer.Ordinal) { startNodeId };
        queue.Enqueue((startNodeId, []));

        while (queue.Count > 0)
        {
            var (currentNodeId, path) = queue.Dequeue();
            if (path.Count >= MaxOffsetBridgeSegments)
            {
                continue;
            }

            foreach (var segment in graph.GetConnectedSegments(currentNodeId))
            {
                if (allVerticalSegmentIds.Contains(segment.Id))
                {
                    continue;
                }

                var nextNodeId = string.Equals(segment.StartNodeId, currentNodeId, StringComparison.Ordinal)
                    ? segment.EndNodeId
                    : segment.StartNodeId;

                if (string.Equals(nextNodeId, targetNodeId, StringComparison.Ordinal))
                {
                    return [.. path, segment];
                }

                if (visitedNodes.Add(nextNodeId))
                {
                    queue.Enqueue((nextNodeId, [.. path, segment]));
                }
            }
        }

        return null;
    }

    private readonly record struct VerticalCandidate(
        MepSegment Segment,
        Point2D PlanCenter,
        double MinZ,
        double MaxZ,
        string BottomNodeId,
        string TopNodeId);

    private sealed record VerticalColumnGroup(
        int Index,
        IReadOnlyList<VerticalCandidate> Candidates,
        Point2D PlanCenter,
        double MinZ,
        double MaxZ,
        double TotalVerticalLength,
        double MaxDiameterFeet,
        string BottomNodeId,
        string TopNodeId,
        ISet<string> NodeIds);
}
