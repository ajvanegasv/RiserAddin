using System.Text.Json.Serialization;
using JetBrains.Annotations;
using RiserAddIn.Core.Domain.Geometry;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Application.DTOs;

/// <summary>
///     Represents a serializable snapshot of an MEP piping system extracted from Revit or loaded from a JSON fixture.
/// </summary>
[PublicAPI]
public sealed record RawMepSystemDump
{
    [JsonPropertyName("systemId")]
    public string SystemId { get; init; } = string.Empty;

    [JsonPropertyName("systemName")]
    public required string SystemName { get; init; }

    [JsonPropertyName("systemCategory")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public MepSystemCategory SystemCategory { get; init; } = MepSystemCategory.DomesticColdWater;

    [JsonPropertyName("levels")]
    public IReadOnlyList<RawLevelDto> Levels { get; init; } = [];

    [JsonPropertyName("nodes")]
    public required IReadOnlyList<RawNodeDto> Nodes { get; init; }

    [JsonPropertyName("segments")]
    public required IReadOnlyList<RawSegmentDto> Segments { get; init; }

    /// <summary>
    ///     Filters this dump by including and/or excluding specific segment IDs.
    ///     Only nodes connected to retained segments (plus all levels) are preserved.
    /// </summary>
    [Pure]
    public RawMepSystemDump FilterBy(
        IEnumerable<string>? includedSegmentIds = null,
        IEnumerable<string>? excludedSegmentIds = null)
    {
        var includedSet = includedSegmentIds is not null
            ? new HashSet<string>(includedSegmentIds, StringComparer.Ordinal)
            : null;

        var excludedSet = excludedSegmentIds is not null
            ? new HashSet<string>(excludedSegmentIds, StringComparer.Ordinal)
            : null;

        var filteredSegments = Segments.Where(segment =>
        {
            if (excludedSet is not null && excludedSet.Contains(segment.Id))
            {
                return false;
            }

            if (includedSet is not null && !includedSet.Contains(segment.Id))
            {
                return false;
            }

            return true;
        }).ToList();

        var activeNodeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var segment in filteredSegments)
        {
            activeNodeIds.Add(segment.StartNodeId);
            activeNodeIds.Add(segment.EndNodeId);
        }

        var filteredNodes = Nodes.Where(node => activeNodeIds.Contains(node.Id)).ToList();

        return this with
        {
            Nodes = filteredNodes,
            Segments = filteredSegments
        };
    }

    /// <summary>
    ///     Merges multiple system dumps into a combined topological dump.
    /// </summary>
    [Pure]
    public static RawMepSystemDump Merge(string combinedName, IEnumerable<RawMepSystemDump> dumps)
    {
        if (string.IsNullOrWhiteSpace(combinedName))
        {
            throw new ArgumentException("Combined system name cannot be null or whitespace.", nameof(combinedName));
        }

        if (dumps is null)
        {
            throw new ArgumentNullException(nameof(dumps));
        }

        var dumpList = dumps.ToList();
        if (dumpList.Count == 0)
        {
            throw new ArgumentException("At least one system dump is required to merge.", nameof(dumps));
        }

        var levels = dumpList
            .SelectMany(d => d.Levels)
            .GroupBy(l => l.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(l => l.ElevationFeet)
            .ToList();

        var nodes = dumpList
            .SelectMany(d => d.Nodes)
            .GroupBy(n => n.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToList();

        var segments = dumpList
            .SelectMany(d => d.Segments)
            .GroupBy(s => s.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToList();

        return new RawMepSystemDump
        {
            SystemId = string.Join("+", dumpList.Select(d => d.SystemId)),
            SystemName = combinedName,
            SystemCategory = dumpList[0].SystemCategory,
            Levels = levels,
            Nodes = nodes,
            Segments = segments
        };
    }

    /// <summary>
    ///     Maps this raw DTO dump into a validated domain <see cref="MepGraph" />.
    /// </summary>
    [Pure]
    public MepGraph ToDomainGraph(ISet<string>? excludedSegmentIds = null)
    {
        var effectiveDump = excludedSegmentIds is not null && excludedSegmentIds.Count > 0
            ? FilterBy(excludedSegmentIds: excludedSegmentIds)
            : this;

        var domainLevels = effectiveDump.Levels
            .Select(level => new LevelInfo(level.Id, level.Name, level.ElevationFeet))
            .ToList();

        var domainNodes = effectiveDump.Nodes
            .Select(node => new MepNode(
                node.Id,
                new Point3D(node.X, node.Y, node.Z),
                node.NodeType,
                node.AssociatedLevelId))
            .ToList();

        var domainSegments = effectiveDump.Segments
            .Select(segment => new MepSegment(
                segment.Id,
                segment.StartNodeId,
                segment.EndNodeId,
                segment.DiameterFeet,
                segment.DiameterDisplay,
                effectiveDump.SystemName))
            .ToList();

        return new MepGraph(
            effectiveDump.SystemName,
            effectiveDump.SystemCategory,
            domainNodes,
            domainSegments,
            domainLevels);
    }
}

/// <summary>
///     Represents a building level in a serialized MEP dump.
/// </summary>
[PublicAPI]
public sealed record RawLevelDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("elevationFeet")] double ElevationFeet);

/// <summary>
///     Represents a 3D topological node in a serialized MEP dump.
/// </summary>
[PublicAPI]
public sealed record RawNodeDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y,
    [property: JsonPropertyName("z")] double Z,
    [property: JsonPropertyName("nodeType")]
    [property: JsonConverter(typeof(JsonStringEnumConverter))]
    MepNodeType NodeType = MepNodeType.Unknown,
    [property: JsonPropertyName("associatedLevelId")] string? AssociatedLevelId = null);

/// <summary>
///     Represents a pipe segment in a serialized MEP dump.
/// </summary>
[PublicAPI]
public sealed record RawSegmentDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("startNodeId")] string StartNodeId,
    [property: JsonPropertyName("endNodeId")] string EndNodeId,
    [property: JsonPropertyName("diameterFeet")] double DiameterFeet,
    [property: JsonPropertyName("diameterDisplay")] string DiameterDisplay);
