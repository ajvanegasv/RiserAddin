using RiserAddIn.Core.Application.DTOs;

namespace RiserAddIn.Core.Application.Interfaces;

/// <summary>
///     Defines the port for extracting MEP piping topology from the underlying CAD/BIM host.
/// </summary>
public interface IMepExtractor
{
    /// <summary>
    ///     Returns a list of Domestic Cold Water piping systems available in the active model.
    /// </summary>
    IReadOnlyList<MepSystemSummaryDto> GetAvailableColdWaterSystems();

    /// <summary>
    ///     Extracts the complete topological dump of a system by its identifier or name.
    /// </summary>
    RawMepSystemDump ExtractSystem(string systemIdOrName);

    /// <summary>
    ///     Attempts to extract the MEP system associated with the currently selected element, if any.
    /// </summary>
    RawMepSystemDump? TryExtractFromCurrentSelection();
}
