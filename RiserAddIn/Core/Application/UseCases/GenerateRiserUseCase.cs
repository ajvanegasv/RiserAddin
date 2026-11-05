using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Application.Interfaces;
using RiserAddIn.Core.Domain.Algorithms;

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
    /// </summary>
    public RiserGenerationResultDto Execute(RiserGenerationOptionsDto options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.SystemIdOrName))
        {
            throw new ArgumentException("System identifier or name is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.DraftingViewName))
        {
            throw new ArgumentException("Drafting view name is required.", nameof(options));
        }

        var rawDump = _mepExtractor.ExtractSystem(options.SystemIdOrName);
        var graph = rawDump.ToDomainGraph();

        var layoutConfig = new LayoutConfiguration(
            GenerateLevelReferenceLines: options.DrawLevelLines);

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
