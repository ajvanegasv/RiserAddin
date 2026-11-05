namespace RiserAddIn.Core.Domain.Models;

/// <summary>
///     Represents a building storey level and its elevation in decimal feet.
/// </summary>
public sealed record LevelInfo(
    string Id,
    string Name,
    double ElevationFeet);
