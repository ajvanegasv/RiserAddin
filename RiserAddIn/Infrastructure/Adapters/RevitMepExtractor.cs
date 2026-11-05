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
    private const double SpatialMergeToleranceFeet = 0.02;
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
        var segments = new List<RawSegmentDto>();

        foreach (var pipe in pipes)
        {
            if (pipe.Location is not LocationCurve { Curve: Line line })
            {
                continue;
            }

            var startXyz = line.GetEndPoint(0);
            var endXyz = line.GetEndPoint(1);

            var startNodeId = FindOrCreateSpatialNode(
                nodes,
                levels,
                new Point3D(Math.Round(startXyz.X, 4), Math.Round(startXyz.Y, 4), Math.Round(startXyz.Z, 4)));

            var endNodeId = FindOrCreateSpatialNode(
                nodes,
                levels,
                new Point3D(Math.Round(endXyz.X, 4), Math.Round(endXyz.Y, 4), Math.Round(endXyz.Z, 4)));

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
            .Select(node =>
            {
                degreeByNodeId.TryGetValue(node.Id, out var degree);
                var nodeType = degree switch
                {
                    1 => MepNodeType.EndCap,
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

    private static string FindOrCreateSpatialNode(
        List<RawNodeDto> existingNodes,
        IReadOnlyList<RawLevelDto> levels,
        Point3D position)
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
            MepNodeType.Unknown,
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
