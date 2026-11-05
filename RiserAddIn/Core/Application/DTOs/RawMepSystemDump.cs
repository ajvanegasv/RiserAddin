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
    ///     Maps this raw DTO dump into a validated domain <see cref="MepGraph" />.
    /// </summary>
    [Pure]
    public MepGraph ToDomainGraph()
    {
        var domainLevels = Levels
            .Select(level => new LevelInfo(level.Id, level.Name, level.ElevationFeet))
            .ToList();

        var domainNodes = Nodes
            .Select(node => new MepNode(
                node.Id,
                new Point3D(node.X, node.Y, node.Z),
                node.NodeType,
                node.AssociatedLevelId))
            .ToList();

        var domainSegments = Segments
            .Select(segment => new MepSegment(
                segment.Id,
                segment.StartNodeId,
                segment.EndNodeId,
                segment.DiameterFeet,
                segment.DiameterDisplay,
                SystemName))
            .ToList();

        return new MepGraph(
            SystemName,
            SystemCategory,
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
