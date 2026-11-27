using System.Text.Json.Serialization;
using JetBrains.Annotations;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Application.DTOs;

/// <summary>
///     Lightweight summary of building levels, MEP systems, and basic topological warnings
///     for LLM inspection without saturating the context window.
/// </summary>
[PublicAPI]
public sealed record ProjectMepSummaryDto
{
    [JsonPropertyName("levels")]
    public IReadOnlyList<LevelSummaryDto> Levels { get; init; } = [];

    [JsonPropertyName("systems")]
    public IReadOnlyList<MepSystemDetailSummaryDto> Systems { get; init; } = [];

    [JsonPropertyName("warnings")]
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>
    ///     Builds a <see cref="ProjectMepSummaryDto"/> from one or more <see cref="RawMepSystemDump"/> instances.
    /// </summary>
    public static ProjectMepSummaryDto FromDumps(IEnumerable<RawMepSystemDump> dumps)
    {
        if (dumps is null)
        {
            throw new ArgumentNullException(nameof(dumps));
        }

        var dumpList = dumps.ToList();
        var levels = dumpList
            .SelectMany(d => d.Levels)
            .GroupBy(l => l.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(l => l.ElevationFeet)
            .Select(l => new LevelSummaryDto(l.Id, l.Name, l.ElevationFeet))
            .ToList();

        var systems = new List<MepSystemDetailSummaryDto>();
        var warnings = new List<string>();

        foreach (var dump in dumpList)
        {
            var equipmentCount = dump.Nodes.Count(n => n.NodeType == MepNodeType.Equipment);
            systems.Add(new MepSystemDetailSummaryDto(
                dump.SystemId,
                dump.SystemName,
                dump.SystemCategory,
                dump.Segments.Count,
                dump.Nodes.Count,
                equipmentCount));

            var nodesWithoutLevel = dump.Nodes.Count(n => string.IsNullOrWhiteSpace(n.AssociatedLevelId));
            if (nodesWithoutLevel > 0)
            {
                warnings.Add($"Sistema '{dump.SystemName}': {nodesWithoutLevel} nodo(s) sin nivel asociado.");
            }

            var nodeDegrees = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var seg in dump.Segments)
            {
                nodeDegrees.TryGetValue(seg.StartNodeId, out var startDeg);
                nodeDegrees[seg.StartNodeId] = startDeg + 1;

                nodeDegrees.TryGetValue(seg.EndNodeId, out var endDeg);
                nodeDegrees[seg.EndNodeId] = endDeg + 1;
            }

            var disconnectedNodes = dump.Nodes.Count(n => !nodeDegrees.ContainsKey(n.Id) || nodeDegrees[n.Id] == 0);
            if (disconnectedNodes > 0)
            {
                warnings.Add($"Sistema '{dump.SystemName}': {disconnectedNodes} nodo(s) desconectado(s).");
            }
        }

        return new ProjectMepSummaryDto
        {
            Levels = levels,
            Systems = systems,
            Warnings = warnings
        };
    }
}

/// <summary>
///     Represents a building level in the project summary.
/// </summary>
[PublicAPI]
public sealed record LevelSummaryDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("elevationFeet")] double ElevationFeet);

/// <summary>
///     Represents a detailed summary of an MEP piping system.
/// </summary>
[PublicAPI]
public sealed record MepSystemDetailSummaryDto(
    [property: JsonPropertyName("systemId")] string SystemId,
    [property: JsonPropertyName("systemName")] string SystemName,
    [property: JsonPropertyName("category")]
    [property: JsonConverter(typeof(JsonStringEnumConverter))]
    MepSystemCategory Category,
    [property: JsonPropertyName("pipeCount")] int PipeCount,
    [property: JsonPropertyName("nodeCount")] int NodeCount,
    [property: JsonPropertyName("equipmentCount")] int EquipmentCount);
