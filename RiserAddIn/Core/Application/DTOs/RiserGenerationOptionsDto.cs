using JetBrains.Annotations;

namespace RiserAddIn.Core.Application.DTOs;

/// <summary>
///     Represents a lightweight summary of an available MEP piping system for UI selection.
/// </summary>
[PublicAPI]
public sealed record MepSystemSummaryDto(
    string Id,
    string Name,
    int PipeCount);

/// <summary>
///     Specifies user options for generating a 2D schematic riser diagram.
/// </summary>
[PublicAPI]
public sealed record RiserGenerationOptionsDto(
    string SystemIdOrName,
    string DraftingViewName = "Esquema Riser - Agua Fría",
    int ViewScale = 50,
    bool DrawLevelLines = true);

/// <summary>
///     Reports the result and metrics of a completed riser generation operation.
/// </summary>
[PublicAPI]
public sealed record RiserGenerationResultDto(
    string SystemName,
    string DraftingViewName,
    int MainRiserSegmentCount,
    int BranchSegmentCount,
    int AnnotationCount);
