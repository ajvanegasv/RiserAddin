using RiserAddIn.Core.Domain.Geometry;

namespace RiserAddIn.Core.Domain.Models;

/// <summary>
///     Represents a connection point or fitting junction in the MEP graph.
/// </summary>
public sealed record MepNode(
    string Id,
    Point3D Position,
    MepNodeType NodeType = MepNodeType.Unknown,
    string? AssociatedLevelId = null);
