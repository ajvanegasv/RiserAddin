using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Application.Interfaces;
using RiserAddIn.Core.Domain.Algorithms;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Application.UseCases;

/// <summary>
///     Orchestrates the end-to-end extraction, 2D schematic layout computation, and drafting view generation for a riser.
/// </summary>
public sealed class GenerateRiserUseCase(
    IMepExtractor mepExtractor,
    ILayoutEngine layoutEngine,
    IRiserDrawer riserDrawer)
{
    private readonly IMepExtractor _mepExtractor = mepExtractor ?? throw new ArgumentNullException(nameof(mepExtractor));
    private readonly ILayoutEngine _layoutEngine = layoutEngine ?? throw new ArgumentNullException(nameof(layoutEngine));
    private readonly IRiserDrawer _riserDrawer = riserDrawer ?? throw new ArgumentNullException(nameof(riserDrawer));

    /// <summary>
    ///     Executes the riser generation workflow for the specified options.
    ///     Accepts an optional synthetic MEP dump for conceptual mode without Revit 3D geometry.
    /// </summary>
    public RiserGenerationResultDto Execute(
        RiserGenerationOptionsDto options,
        RawMepSystemDump? syntheticDump = null)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        var systemIdentifier = string.IsNullOrWhiteSpace(options.SystemIdOrName)
            ? syntheticDump?.SystemName ?? string.Empty
            : options.SystemIdOrName;

        if (string.IsNullOrWhiteSpace(systemIdentifier) && syntheticDump is null)
        {
            throw new ArgumentException("System identifier or name is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.DraftingViewName))
        {
            throw new ArgumentException("Drafting view name is required.", nameof(options));
        }

        var rawDump = syntheticDump ?? _mepExtractor.ExtractSystem(systemIdentifier);

        // Apply segment exclusion and inclusion overrides BEFORE RiserDetector
        var effectiveDump = rawDump;
        if (options.Overrides is not null &&
            (options.Overrides.ExcludedSegmentIds?.Count > 0 || options.Overrides.IncludedSegmentIds?.Count > 0))
        {
            effectiveDump = effectiveDump.FilterBy(
                includedSegmentIds: options.Overrides.IncludedSegmentIds,
                excludedSegmentIds: options.Overrides.ExcludedSegmentIds);
        }

        var graph = effectiveDump.ToDomainGraph();

        var layoutConfig = new LayoutConfiguration(
            GenerateLevelReferenceLines: options.DrawLevelLines,
            CustomLevelNames: options.Overrides?.CustomLevelNames,
            CustomColumnLabels: options.Overrides?.CustomColumnLabels,
            CustomEquipmentLabels: options.Overrides?.CustomEquipmentLabels,
            ColumnSortOrder: options.Overrides?.ColumnSortOrder ?? ColumnSortOrder.Default);

        var diagram = _layoutEngine.GenerateLayout(graph, layoutConfig);

        _riserDrawer.DrawSchematic(diagram, options);

        return new RiserGenerationResultDto(
            diagram.SystemName,
            options.DraftingViewName,
            diagram.MainRiserLines.Count,
            diagram.BranchLines.Count,
            diagram.Annotations.Count);
    }
}
