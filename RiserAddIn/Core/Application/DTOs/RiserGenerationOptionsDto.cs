using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace RiserAddIn.Core.Application.DTOs;

/// <summary>
///     Represents a lightweight summary of an available MEP piping system for UI selection.
/// </summary>
[PublicAPI]
public sealed record MepSystemSummaryDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("pipeCount")] int PipeCount);

/// <summary>
///     Specifies user options for generating a 2D schematic riser diagram.
/// </summary>
[PublicAPI]
public sealed record RiserGenerationOptionsDto(
    [property: JsonPropertyName("systemIdOrName")] string SystemIdOrName,
    [property: JsonPropertyName("draftingViewName")] string DraftingViewName = "Esquema Riser - Agua Fría",
    [property: JsonPropertyName("viewScale")] int ViewScale = 50,
    [property: JsonPropertyName("drawLevelLines")] bool DrawLevelLines = true,
    [property: JsonPropertyName("overrides")] RiserPlanOverridesDto? Overrides = null);

/// <summary>
///     Reports the result and metrics of a completed riser generation operation.
/// </summary>
[PublicAPI]
public sealed record RiserGenerationResultDto(
    [property: JsonPropertyName("systemName")] string SystemName,
    [property: JsonPropertyName("draftingViewName")] string DraftingViewName,
    [property: JsonPropertyName("mainRiserSegmentCount")] int MainRiserSegmentCount,
    [property: JsonPropertyName("branchSegmentCount")] int BranchSegmentCount,
    [property: JsonPropertyName("annotationCount")] int AnnotationCount,
    [property: JsonPropertyName("warnings")] IReadOnlyList<string>? Warnings = null)
{
    /// <summary>
    ///     Gets the warnings list, defaulting to an empty list when null.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<string> WarningsList => Warnings ?? [];
}
