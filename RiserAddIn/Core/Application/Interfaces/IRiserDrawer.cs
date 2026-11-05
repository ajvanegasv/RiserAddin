using RiserAddIn.Core.Application.DTOs;
using RiserAddIn.Core.Domain.Models;

namespace RiserAddIn.Core.Application.Interfaces;

/// <summary>
///     Defines the port for rendering a calculated 2D schematic diagram into a host drafting view.
/// </summary>
public interface IRiserDrawer
{
    /// <summary>
    ///     Draws all pipe lines, level reference lines, and text annotations in a drafting view.
    /// </summary>
    void DrawSchematic(SchematicDiagram2D diagram, RiserGenerationOptionsDto options);
}
