namespace RiserAddIn.Core.Domain.Models;

/// <summary>
///     Identifies the hydraulic classification of a piping system.
/// </summary>
public enum MepSystemCategory
{
    DomesticColdWater = 0,
    DomesticHotWater = 1,
    Sanitary = 2,
    Vent = 3,
    FireProtection = 4,
    Other = 99
}

/// <summary>
///     Classifies the topological role of a node within the piping network.
/// </summary>
public enum MepNodeType
{
    Unknown = 0,
    EndCap = 1,
    Elbow = 2,
    Tee = 3,
    Cross = 4,
    Transition = 5,
    FixtureConnection = 6,
    Equipment = 7
}

/// <summary>
///     Represents the spatial orientation of a pipe segment.
/// </summary>
public enum SegmentOrientation
{
    Vertical = 0,
    Horizontal = 1,
    Sloped = 2
}

/// <summary>
///     Specifies the ordering rule for riser columns when multiple stacks are present.
/// </summary>
public enum ColumnSortOrder
{
    Default = 0,
    LeftToRight = 1,
    RightToLeft = 2
}
