using System.Globalization;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Application.Interfaces;
using RiserAddIn.Core.Domain.Geometry;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Infrastructure.Adapters;

/// <summary>
///     Extracts Domestic Cold Water piping networks from an Autodesk Revit document into plain DTO models.
/// </summary>
public sealed class RevitMepExtractor(UIDocument uiDocument) : IMepExtractor
{
    private const double SpatialMergeToleranceFeet = 0.05;
    private const double DisconnectedGapFallbackToleranceFeet = 0.75;
    private readonly UIDocument _uiDocument = uiDocument ?? throw new ArgumentNullException(nameof(uiDocument));
    private Document Document => _uiDocument.Document;

    /// <inheritdoc />
    public IReadOnlyList<MepSystemSummaryDto> GetAvailableColdWaterSystems()
    {
        var pipingSystems = Document.CollectElements()
            .OfClass<PipingSystem>()
            .ToElements()
            .OfType<PipingSystem>();

        var summaries = new List<MepSystemSummaryDto>();

        foreach (var system in pipingSystems)
        {
            if (system.SystemType != PipeSystemType.DomesticColdWater)
            {
                continue;
            }

            var pipes = GetSystemPipes(system);
            if (pipes.Count == 0)
            {
                continue;
            }

            summaries.Add(new MepSystemSummaryDto(
                GetElementIdentifier(system.Id),
                system.Name,
                pipes.Count));
        }

        return summaries
            .OrderBy(summary => summary.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc />
    public ProjectMepSummaryDto GetProjectSummary()
    {
        var levels = Document.CollectElements()
            .OfClass<Level>()
            .ToElements()
            .OfType<Level>()
            .OrderBy(level => level.Elevation)
            .Select(level => new LevelSummaryDto(
                GetElementIdentifier(level.Id),
                level.Name,
                Math.Round(level.Elevation, 4)))
            .ToList();

        var pipingSystems = Document.CollectElements()
            .OfClass<PipingSystem>()
            .ToElements()
            .OfType<PipingSystem>()
            .ToList();

        var systemSummaries = new List<MepSystemDetailSummaryDto>();
        var warnings = new List<string>();

        foreach (var system in pipingSystems)
        {
            var pipes = GetSystemPipes(system);
            if (pipes.Count == 0)
            {
                continue;
            }

            var category = system.SystemType switch
            {
                PipeSystemType.DomesticColdWater => MepSystemCategory.DomesticColdWater,
                PipeSystemType.DomesticHotWater => MepSystemCategory.DomesticHotWater,
                PipeSystemType.Sanitary => MepSystemCategory.Sanitary,
                PipeSystemType.Vent => MepSystemCategory.Vent,
                _ => MepSystemCategory.Other
            };

            var equipmentCount = 0;
            foreach (Element? element in system.PipingNetwork)
            {
                if (element is FamilyInstance { MEPModel: not null })
                {
                    equipmentCount++;
                }
            }

            systemSummaries.Add(new MepSystemDetailSummaryDto(
                GetElementIdentifier(system.Id),
                system.Name,
                category,
                pipes.Count,
                pipes.Count * 2,
                equipmentCount));
        }

        return new ProjectMepSummaryDto
        {
            Levels = levels,
            Systems = systemSummaries,
            Warnings = warnings
        };
    }

    /// <inheritdoc />
    public RawMepSystemDump ExtractSystem(string systemIdOrName)
    {
        if (string.IsNullOrWhiteSpace(systemIdOrName))
        {
            throw new ArgumentException("System identifier or name cannot be null or whitespace.", nameof(systemIdOrName));
        }

        var pipingSystems = Document.CollectElements()
            .OfClass<PipingSystem>()
            .ToElements()
            .OfType<PipingSystem>();

        var targetSystem = pipingSystems.FirstOrDefault(system =>
            string.Equals(GetElementIdentifier(system.Id), systemIdOrName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(system.Name, systemIdOrName, StringComparison.OrdinalIgnoreCase));

        if (targetSystem is null)
        {
            throw new InvalidOperationException(
                $"Piping system '{systemIdOrName}' was not found in the active Revit document.");
        }

        return BuildRawDumpFromSystem(targetSystem);
    }

    /// <inheritdoc />
    public RawMepSystemDump ExtractSystems(IReadOnlyList<string> systemIdsOrNames)
    {
        if (systemIdsOrNames is null || systemIdsOrNames.Count == 0)
        {
            throw new ArgumentException("At least one system identifier or name is required.", nameof(systemIdsOrNames));
        }

        if (systemIdsOrNames.Count == 1)
        {
            return ExtractSystem(systemIdsOrNames[0]);
        }

        var dumps = systemIdsOrNames.Select(ExtractSystem).ToList();
        var combinedName = string.Join(" + ", dumps.Select(d => d.SystemName));
        return RawMepSystemDump.Merge(combinedName, dumps);
    }

    /// <inheritdoc />
    public RawMepSystemDump? TryExtractFromCurrentSelection()
    {
        var selectedIds = _uiDocument.Selection.GetElementIds();
        if (selectedIds.Count == 0)
        {
            return null;
        }

        foreach (var elementId in selectedIds)
        {
            var element = Document.GetElement(elementId);
            if (element is PipingSystem directSystem)
            {
                return BuildRawDumpFromSystem(directSystem);
            }

            if (element is MEPCurve { MEPSystem: PipingSystem curveSystem })
            {
                return BuildRawDumpFromSystem(curveSystem);
            }

            if (element is FamilyInstance { MEPModel.ConnectorManager: { } connectorManager })
            {
                foreach (Connector? connector in connectorManager.Connectors)
                {
                    if (connector?.MEPSystem is PipingSystem fittingSystem)
                    {
                        return BuildRawDumpFromSystem(fittingSystem);
                    }
                }
            }
        }

        return null;
    }

    private RawMepSystemDump BuildRawDumpFromSystem(PipingSystem pipingSystem)
    {
        var levels = Document.CollectElements()
            .OfClass<Level>()
            .ToElements()
            .OfType<Level>()
            .OrderBy(level => level.Elevation)
            .Select(level => new RawLevelDto(
                GetElementIdentifier(level.Id),
                level.Name,
                Math.Round(level.Elevation, 4)))
            .ToList();

        var pipes = GetSystemPipes(pipingSystem);
        var nodes = new List<RawNodeDto>();
        var nodeIdByFittingClusterKey = new Dictionary<string, string>(StringComparer.Ordinal);
        var segments = new List<RawSegmentDto>();

        foreach (var pipe in pipes)
        {
            if (pipe.Location is not LocationCurve { Curve: Line line })
            {
                continue;
            }

            var startXyz = line.GetEndPoint(0);
            var endXyz = line.GetEndPoint(1);

            var startNodeId = ResolvePipeEndNode(
                pipe,
                startXyz,
                nodes,
                nodeIdByFittingClusterKey,
                levels);

            var endNodeId = ResolvePipeEndNode(
                pipe,
                endXyz,
                nodes,
                nodeIdByFittingClusterKey,
                levels);

            if (string.Equals(startNodeId, endNodeId, StringComparison.Ordinal))
            {
                continue;
            }

            var diameterParameter = pipe.FindParameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);
            var diameterFeet = diameterParameter?.AsDouble() ?? 0.0833;

            var sizeParameter = pipe.FindParameter(BuiltInParameter.RBS_CALCULATED_SIZE);
            var diameterDisplay = sizeParameter?.AsString();
            if (string.IsNullOrWhiteSpace(diameterDisplay))
            {
                diameterDisplay = FormatNominalInches(diameterFeet);
            }

            segments.Add(new RawSegmentDto(
                $"SEG_{GetElementIdentifier(pipe.Id)}",
                startNodeId,
                endNodeId,
                Math.Round(diameterFeet, 4),
                diameterDisplay!));
        }

        // Fallback pass: bridge small fitting gaps for pipes modeled without active Revit connector links
        MergeNearbyDegreeOneNodesAcrossFittingGaps(nodes, segments);

        // Classify node topology by degree
        var degreeByNodeId = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var segment in segments)
        {
            degreeByNodeId.TryGetValue(segment.StartNodeId, out var startDegree);
            degreeByNodeId[segment.StartNodeId] = startDegree + 1;

            degreeByNodeId.TryGetValue(segment.EndNodeId, out var endDegree);
            degreeByNodeId[segment.EndNodeId] = endDegree + 1;
        }

        var classifiedNodes = nodes
            .Where(node => degreeByNodeId.GetValueOrDefault(node.Id) > 0)
            .Select(node =>
            {
                var degree = degreeByNodeId.GetValueOrDefault(node.Id);
                var nodeType = degree switch
                {
                    1 => node.NodeType == MepNodeType.FixtureConnection ? MepNodeType.FixtureConnection : MepNodeType.EndCap,
                    2 => MepNodeType.Elbow,
                    3 => MepNodeType.Tee,
                    >= 4 => MepNodeType.Cross,
                    _ => MepNodeType.Unknown
                };
                return node with { NodeType = nodeType };
            })
            .ToList();

        var systemCategory = pipingSystem.SystemType switch
        {
            PipeSystemType.DomesticColdWater => MepSystemCategory.DomesticColdWater,
            PipeSystemType.DomesticHotWater => MepSystemCategory.DomesticHotWater,
            PipeSystemType.Sanitary => MepSystemCategory.Sanitary,
            PipeSystemType.Vent => MepSystemCategory.Vent,
            _ => MepSystemCategory.Other
        };

        return new RawMepSystemDump
        {
            SystemId = GetElementIdentifier(pipingSystem.Id),
            SystemName = pipingSystem.Name,
            SystemCategory = systemCategory,
            Levels = levels,
            Nodes = classifiedNodes,
            Segments = segments
        };
    }

    private static List<Pipe> GetSystemPipes(PipingSystem pipingSystem)
    {
        var pipes = new List<Pipe>();
        foreach (Element? element in pipingSystem.PipingNetwork)
        {
            if (element is Pipe pipe)
            {
                pipes.Add(pipe);
            }
        }

        return pipes;
    }

    private static string ResolvePipeEndNode(
        Pipe pipe,
        XYZ endpointXyz,
        List<RawNodeDto> existingNodes,
        Dictionary<string, string> nodeIdByFittingClusterKey,
        IReadOnlyList<RawLevelDto> levels)
    {
        var endpointConnector = FindClosestDomainPipingConnector(pipe, endpointXyz);
        if (endpointConnector is not null && endpointConnector.IsConnected)
        {
            var (clusterKey, clusterCenter, isFixture) = TraceConnectedJunction(endpointConnector, endpointXyz);
            if (clusterKey is not null)
            {
                if (nodeIdByFittingClusterKey.TryGetValue(clusterKey, out var mappedNodeId))
                {
                    return mappedNodeId;
                }

                var nodeId = FindOrCreateSpatialNode(
                    existingNodes,
                    levels,
                    clusterCenter,
                    isFixture ? MepNodeType.FixtureConnection : MepNodeType.Unknown);

                nodeIdByFittingClusterKey[clusterKey] = nodeId;
                return nodeId;
            }
        }

        var fallbackPoint = new Point3D(
            Math.Round(endpointXyz.X, 4),
            Math.Round(endpointXyz.Y, 4),
            Math.Round(endpointXyz.Z, 4));

        return FindOrCreateSpatialNode(existingNodes, levels, fallbackPoint, MepNodeType.Unknown);
    }

    private static Connector? FindClosestDomainPipingConnector(Pipe pipe, XYZ targetPoint)
    {
        var connectorSet = pipe.ConnectorManager?.Connectors;
        if (connectorSet is null)
        {
            return null;
        }

        Connector? bestConnector = null;
        var bestDistance = double.MaxValue;

        foreach (Connector? connector in connectorSet)
        {
            if (connector is null || connector.Domain != Domain.DomainPiping)
            {
                continue;
            }

            if (connector.ConnectorType != ConnectorType.End &&
                connector.ConnectorType != ConnectorType.Curve)
            {
                continue;
            }

            var distance = connector.Origin.DistanceTo(targetPoint);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestConnector = connector;
            }
        }

        return bestConnector;
    }

    private static (string? ClusterKey, Point3D Position, bool IsFixture) TraceConnectedJunction(
        Connector pipeConnector,
        XYZ fallbackOrigin)
    {
        var visitedFittingIds = new SortedSet<string>(StringComparer.Ordinal);
        var fittingPoints = new List<XYZ>();
        var queue = new Queue<Connector>();
        var isFixture = false;
        string? directPipePeerKey = null;

        queue.Enqueue(pipeConnector);

        while (queue.Count > 0)
        {
            var currentConnector = queue.Dequeue();
            foreach (Connector? refConnector in currentConnector.AllRefs)
            {
                if (refConnector?.Owner is null || refConnector.Owner.Id == currentConnector.Owner.Id)
                {
                    continue;
                }

                if (refConnector.Domain != Domain.DomainPiping)
                {
                    continue;
                }

                var owner = refConnector.Owner;
                if (owner is Pipe otherPipe)
                {
                    if (visitedFittingIds.Count == 0)
                    {
                        var idA = GetElementIdentifier(pipeConnector.Owner.Id);
                        var idB = GetElementIdentifier(otherPipe.Id);
                        var orderedPair = string.CompareOrdinal(idA, idB) <= 0
                            ? $"{idA}_{idB}"
                            : $"{idB}_{idA}";
                        var mid = (pipeConnector.Origin + refConnector.Origin) * 0.5;
                        directPipePeerKey = $"PIPEJOIN_{orderedPair}_{Math.Round(mid.X, 2)}_{Math.Round(mid.Y, 2)}_{Math.Round(mid.Z, 2)}";
                        fittingPoints.Add(mid);
                    }
                    continue;
                }

                if (owner is FamilyInstance familyInstance)
                {
                    var fittingId = GetElementIdentifier(familyInstance.Id);
                    if (!visitedFittingIds.Add(fittingId))
                    {
                        continue;
                    }

                    var categoryId = familyInstance.Category?.Id;
                    if (categoryId == BuiltInCategory.OST_PlumbingFixtures.ToElementId() ||
                        categoryId == BuiltInCategory.OST_MechanicalEquipment.ToElementId())
                    {
                        isFixture = true;
                        fittingPoints.Add(refConnector.Origin);
                        continue;
                    }

                    fittingPoints.Add(GetFittingWorkPoint(familyInstance, refConnector.Origin));

                    var fittingConnectors = familyInstance.MEPModel?.ConnectorManager?.Connectors;
                    if (fittingConnectors is null)
                    {
                        continue;
                    }

                    foreach (Connector? fittingConn in fittingConnectors)
                    {
                        if (fittingConn is not null &&
                            fittingConn.Domain == Domain.DomainPiping &&
                            fittingConn.IsConnected)
                        {
                            queue.Enqueue(fittingConn);
                        }
                    }
                }
            }
        }

        if (visitedFittingIds.Count > 0)
        {
            var avgX = fittingPoints.Average(point => point.X);
            var avgY = fittingPoints.Average(point => point.Y);
            var avgZ = fittingPoints.Average(point => point.Z);
            var clusterKey = $"FIT_{string.Join("_", visitedFittingIds)}";
            return (clusterKey, new Point3D(Math.Round(avgX, 4), Math.Round(avgY, 4), Math.Round(avgZ, 4)), isFixture);
        }

        if (directPipePeerKey is not null && fittingPoints.Count > 0)
        {
            var pt = fittingPoints[0];
            return (directPipePeerKey, new Point3D(Math.Round(pt.X, 4), Math.Round(pt.Y, 4), Math.Round(pt.Z, 4)), false);
        }

        return (null, new Point3D(Math.Round(fallbackOrigin.X, 4), Math.Round(fallbackOrigin.Y, 4), Math.Round(fallbackOrigin.Z, 4)), false);
    }

    private static XYZ GetFittingWorkPoint(FamilyInstance fitting, XYZ fallbackConnectorOrigin)
    {
        var connectors = fitting.MEPModel?.ConnectorManager?.Connectors;
        if (connectors is not null)
        {
            var origins = new List<XYZ>();
            var directions = new List<XYZ>();

            foreach (Connector? connector in connectors)
            {
                if (connector is null || connector.Domain != Domain.DomainPiping)
                {
                    continue;
                }

                origins.Add(connector.Origin);
                directions.Add(connector.CoordinateSystem.BasisZ);
            }

            if (origins.Count == 2)
            {
                var intersection = TryComputeLineIntersection(origins[0], directions[0], origins[1], directions[1]);
                if (intersection is not null)
                {
                    return intersection;
                }
            }

            if (origins.Count > 0)
            {
                var sum = XYZ.Zero;
                foreach (var origin in origins)
                {
                    sum += origin;
                }

                return sum / origins.Count;
            }
        }

        if (fitting.Location is LocationPoint { Point: { } locationPoint })
        {
            return locationPoint;
        }

        return fallbackConnectorOrigin;
    }

    private static XYZ? TryComputeLineIntersection(XYZ p1, XYZ d1, XYZ p2, XYZ d2)
    {
        var cross = d1.CrossProduct(d2);
        var denom = cross.GetLength();
        if (denom < 1e-4)
        {
            return (p1 + p2) * 0.5;
        }

        var diff = p2 - p1;
        var t = diff.CrossProduct(d2).DotProduct(cross) / (denom * denom);
        var pointOnLine1 = p1 + d1 * t;
        return pointOnLine1;
    }

    private static void MergeNearbyDegreeOneNodesAcrossFittingGaps(
        List<RawNodeDto> nodes,
        List<RawSegmentDto> segments)
    {
        var degreeByNodeId = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var segment in segments)
        {
            degreeByNodeId[segment.StartNodeId] = degreeByNodeId.GetValueOrDefault(segment.StartNodeId) + 1;
            degreeByNodeId[segment.EndNodeId] = degreeByNodeId.GetValueOrDefault(segment.EndNodeId) + 1;
        }

        var openNodes = nodes
            .Where(node => degreeByNodeId.GetValueOrDefault(node.Id) == 1)
            .ToList();

        var replacements = new Dictionary<string, string>(StringComparer.Ordinal);

        for (var i = 0; i < openNodes.Count; i++)
        {
            var nodeA = openNodes[i];
            if (replacements.ContainsKey(nodeA.Id))
            {
                continue;
            }

            var posA = new Point3D(nodeA.X, nodeA.Y, nodeA.Z);

            for (var j = i + 1; j < openNodes.Count; j++)
            {
                var nodeB = openNodes[j];
                if (replacements.ContainsKey(nodeB.Id))
                {
                    continue;
                }

                // Do not collapse both ends of the same pipe segment
                var belongsToSameSegment = segments.Any(seg =>
                    (seg.StartNodeId == nodeA.Id && seg.EndNodeId == nodeB.Id) ||
                    (seg.StartNodeId == nodeB.Id && seg.EndNodeId == nodeA.Id));

                if (belongsToSameSegment)
                {
                    continue;
                }

                var posB = new Point3D(nodeB.X, nodeB.Y, nodeB.Z);
                if (posA.DistanceTo(posB) <= DisconnectedGapFallbackToleranceFeet)
                {
                    replacements[nodeB.Id] = nodeA.Id;
                }
            }
        }

        if (replacements.Count == 0)
        {
            return;
        }

        for (var i = 0; i < segments.Count; i++)
        {
            var seg = segments[i];
            var newStart = replacements.GetValueOrDefault(seg.StartNodeId, seg.StartNodeId);
            var newEnd = replacements.GetValueOrDefault(seg.EndNodeId, seg.EndNodeId);
            if (newStart != seg.StartNodeId || newEnd != seg.EndNodeId)
            {
                segments[i] = seg with { StartNodeId = newStart, EndNodeId = newEnd };
            }
        }
    }

    private static string FindOrCreateSpatialNode(
        List<RawNodeDto> existingNodes,
        IReadOnlyList<RawLevelDto> levels,
        Point3D position,
        MepNodeType initialNodeType)
    {
        foreach (var existing in existingNodes)
        {
            var existingPoint = new Point3D(existing.X, existing.Y, existing.Z);
            if (existingPoint.DistanceTo(position) <= SpatialMergeToleranceFeet)
            {
                return existing.Id;
            }
        }

        var nodeId = $"N{existingNodes.Count + 1:D2}";
        var associatedLevelId = levels
            .Where(level => level.ElevationFeet <= position.Z + 0.5)
            .OrderByDescending(level => level.ElevationFeet)
            .FirstOrDefault()?.Id;

        existingNodes.Add(new RawNodeDto(
            nodeId,
            position.X,
            position.Y,
            position.Z,
            initialNodeType,
            associatedLevelId));

        return nodeId;
    }

    private static string FormatNominalInches(double diameterFeet)
    {
        var inches = diameterFeet * 12.0;
        return $"{inches.ToString("0.##", CultureInfo.InvariantCulture)}\"";
    }

    private static string GetElementIdentifier(ElementId elementId)
    {
#if REVIT2024_OR_GREATER
        return elementId.Value.ToString(CultureInfo.InvariantCulture);
#else
        return elementId.IntegerValue.ToString(CultureInfo.InvariantCulture);
#endif
    }
}
