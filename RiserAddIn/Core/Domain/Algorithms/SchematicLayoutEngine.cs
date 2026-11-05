using JetBrains.Annotations;
using RiserAddIn.Core.Domain.Geometry;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Domain.Algorithms;

/// <summary>
///     Generates an orthogonal 2D riser schematic where the main vertical column lies at X = 0
///     and floor branches project horizontally along the X axis at their respective elevations.
/// </summary>
public sealed class SchematicLayoutEngine(RiserDetector? riserDetector = null) : ILayoutEngine
{
    private readonly RiserDetector _riserDetector = riserDetector ?? new RiserDetector();

    /// <inheritdoc />
    [Pure]
    public SchematicDiagram2D GenerateLayout(MepGraph graph, LayoutConfiguration? configuration = null)
    {
        if (graph is null)
        {
            throw new ArgumentNullException(nameof(graph));
        }

        var config = configuration ?? new LayoutConfiguration();
        var mainRiser = _riserDetector.DetectMainRiser(graph);

        var pipeLines = new List<Line2D>();
        var annotations = new List<TextAnnotation2D>();
        var visitedSegmentIds = new HashSet<string>(StringComparer.Ordinal);
        var projectedNodePositions = new Dictionary<string, Point2D>(StringComparer.Ordinal);

        // 1. Project Main Vertical Riser segments along X = config.RiserXCoordinateFeet (default 0.0)
        foreach (var riserSegment in mainRiser.OrderedSegments)
        {
            visitedSegmentIds.Add(riserSegment.Id);

            var start3D = graph.GetNode(riserSegment.StartNodeId).Position;
            var end3D = graph.GetNode(riserSegment.EndNodeId).Position;

            var start2D = new Point2D(config.RiserXCoordinateFeet, start3D.Z);
            var end2D = new Point2D(config.RiserXCoordinateFeet, end3D.Z);

            projectedNodePositions[riserSegment.StartNodeId] = start2D;
            projectedNodePositions[riserSegment.EndNodeId] = end2D;

            var line2D = new Line2D(start2D, end2D, riserSegment.Id, IsMainRiser: true);
            pipeLines.Add(line2D);
            annotations.Add(CreateDiameterAnnotation(line2D, riserSegment.DiameterDisplay, config.AnnotationOffsetFeet));
        }

        // 2. Traverse branches starting from each node on the main riser column
        var orderedRiserNodeIds = mainRiser.RiserNodeIds
            .OrderBy(nodeId => graph.GetNode(nodeId).Position.Z)
            .ToList();

        foreach (var riserNodeId in orderedRiserNodeIds)
        {
            var connectedBranches = graph.GetConnectedSegments(riserNodeId)
                .Where(segment => !visitedSegmentIds.Contains(segment.Id))
                .ToList();

            if (connectedBranches.Count == 0)
            {
                continue;
            }

            foreach (var branchSegment in connectedBranches)
            {
                if (visitedSegmentIds.Contains(branchSegment.Id))
                {
                    continue;
                }

                TraverseAndProjectBranch(
                    graph,
                    riserNodeId,
                    branchSegment,
                    mainRiser.PlanPosition,
                    config,
                    visitedSegmentIds,
                    projectedNodePositions,
                    pipeLines,
                    annotations);
            }
        }

        // 3. Generate Level Reference Lines and Level Labels
        var levelLines = new List<Line2D>();
        if (config.GenerateLevelReferenceLines && graph.Levels.Count > 0)
        {
            var maxRightExtent = pipeLines.Count > 0
                ? Math.Max(config.LevelLineHalfSpanFeet, pipeLines.Max(line => Math.Max(line.Start.X, line.End.X)) + 3.0)
                : config.LevelLineHalfSpanFeet;

            var minLeftExtent = pipeLines.Count > 0
                ? Math.Min(-4.0, pipeLines.Min(line => Math.Min(line.Start.X, line.End.X)) - 3.0)
                : -4.0;

            foreach (var level in graph.Levels)
            {
                var levelStart = new Point2D(minLeftExtent, level.ElevationFeet);
                var levelEnd = new Point2D(maxRightExtent, level.ElevationFeet);
                var levelLineId = $"LEVEL_{level.Id}";

                levelLines.Add(new Line2D(levelStart, levelEnd, levelLineId, IsMainRiser: false));
                annotations.Add(new TextAnnotation2D(
                    new Point2D(minLeftExtent + 0.5, level.ElevationFeet + config.AnnotationOffsetFeet),
                    $"{level.Name} ({level.ElevationFeet:0.##} ft)",
                    levelLineId));
            }
        }

        return new SchematicDiagram2D(
            graph.SystemName,
            pipeLines,
            levelLines,
            annotations);
    }

    private static void TraverseAndProjectBranch(
        MepGraph graph,
        string rootRiserNodeId,
        MepSegment initialSegment,
        Point2D riserPlanCenter,
        LayoutConfiguration config,
        HashSet<string> visitedSegmentIds,
        Dictionary<string, Point2D> projectedNodePositions,
        List<Line2D> pipeLines,
        List<TextAnnotation2D> annotations)
    {
        // Determine horizontal branch direction (+1 right or -1 left) from 3D vector relative to riser center
        var firstOtherNodeId = initialSegment.StartNodeId == rootRiserNodeId
            ? initialSegment.EndNodeId
            : initialSegment.StartNodeId;
        var firstOtherPos = graph.GetNode(firstOtherNodeId).Position;
        var deltaX = firstOtherPos.X - riserPlanCenter.X;
        var deltaY = firstOtherPos.Y - riserPlanCenter.Y;

        // Supply incoming pipes at the bottom of the riser go left (-1) if deltaX < 0, floor distribution branches go right (+1) by default unless clearly directed to -X
        var horizontalDirection = deltaX < -0.1 && Math.Abs(deltaX) >= Math.Abs(deltaY) ? -1.0 : 1.0;

        var queue = new Queue<(string FromNodeId, MepSegment Segment, double DirectionSign)>();
        queue.Enqueue((rootRiserNodeId, initialSegment, horizontalDirection));

        while (queue.Count > 0)
        {
            var (fromNodeId, currentSegment, directionSign) = queue.Dequeue();
            if (!visitedSegmentIds.Add(currentSegment.Id))
            {
                continue;
            }

            var toNodeId = currentSegment.StartNodeId == fromNodeId
                ? currentSegment.EndNodeId
                : currentSegment.StartNodeId;

            var from3D = graph.GetNode(fromNodeId).Position;
            var to3D = graph.GetNode(toNodeId).Position;
            var from2D = projectedNodePositions[fromNodeId];

            var orientation = currentSegment.GetOrientation(from3D, to3D);
            Point2D to2D;

            if (orientation == SegmentOrientation.Vertical)
            {
                // Secondary vertical drop or rise (e.g. fixture riser drop) preserves X and changes Y by deltaZ
                var deltaZ = to3D.Z - from3D.Z;
                to2D = new Point2D(from2D.X, from2D.Y + deltaZ);
            }
            else
            {
                // Horizontal branch: strictly orthogonal at Y = from2D.Y
                var planLength = from3D.HorizontalDistanceTo(to3D) * config.BranchScaleFactor;
                var schematicLength = Math.Max(config.MinimumBranchSegmentLengthFeet, planLength);
                to2D = new Point2D(from2D.X + directionSign * schematicLength, from2D.Y);
            }

            projectedNodePositions[toNodeId] = to2D;

            var line2D = new Line2D(from2D, to2D, currentSegment.Id, IsMainRiser: false);
            pipeLines.Add(line2D);
            annotations.Add(CreateDiameterAnnotation(line2D, currentSegment.DiameterDisplay, config.AnnotationOffsetFeet));

            foreach (var nextSegment in graph.GetConnectedSegments(toNodeId))
            {
                if (!visitedSegmentIds.Contains(nextSegment.Id))
                {
                    queue.Enqueue((toNodeId, nextSegment, directionSign));
                }
            }
        }
    }

    private static TextAnnotation2D CreateDiameterAnnotation(
        Line2D line,
        string diameterDisplay,
        double offsetFeet)
    {
        var midpoint = line.Midpoint;
        var labelText = diameterDisplay.StartsWith("Ø", StringComparison.Ordinal)
            ? diameterDisplay
            : $"Ø {diameterDisplay}";

        var position = line.IsVertical()
            ? new Point2D(midpoint.X - offsetFeet, midpoint.Y)
            : new Point2D(midpoint.X, midpoint.Y + offsetFeet);

        return new TextAnnotation2D(position, labelText, line.SegmentId);
    }
}
