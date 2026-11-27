using System.Text.Json.Serialization;
using JetBrains.Annotations;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Application.DTOs;

/// <summary>
///     Specifies external AI or user decisions and overrides for 2D schematic riser generation.
/// </summary>
[PublicAPI]
public sealed record RiserPlanOverridesDto
{
    [JsonPropertyName("includedSegmentIds")]
    public IReadOnlyList<string>? IncludedSegmentIds { get; init; }

    [JsonPropertyName("excludedSegmentIds")]
    public IReadOnlyList<string>? ExcludedSegmentIds { get; init; }

    [JsonPropertyName("customLevelNames")]
    public IReadOnlyDictionary<string, string>? CustomLevelNames { get; init; }

    [JsonPropertyName("customColumnLabels")]
    public IReadOnlyDictionary<string, string>? CustomColumnLabels { get; init; }

    [JsonPropertyName("customEquipmentLabels")]
    public IReadOnlyDictionary<string, string>? CustomEquipmentLabels { get; init; }

    [JsonPropertyName("columnSortOrder")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ColumnSortOrder ColumnSortOrder { get; init; } = ColumnSortOrder.Default;
}
