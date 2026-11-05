using JetBrains.Annotations;

namespace RiserAddIn.Core.Domain.Models;

/// <summary>
///     Represents the complete topological graph of a single MEP piping system.
/// </summary>
public sealed class MepGraph
{
    private readonly Dictionary<string, MepNode> _nodesById;
    private readonly Dictionary<string, List<MepSegment>> _adjacencyList;

    public MepGraph(
        string systemName,
        MepSystemCategory category,
        IEnumerable<MepNode> nodes,
        IEnumerable<MepSegment> segments,
        IEnumerable<LevelInfo>? levels = null)
    {
        if (string.IsNullOrWhiteSpace(systemName))
        {
            throw new ArgumentException("System name cannot be null or whitespace.", nameof(systemName));
        }

        if (nodes is null)
        {
            throw new ArgumentNullException(nameof(nodes));
        }

        if (segments is null)
        {
            throw new ArgumentNullException(nameof(segments));
        }

        SystemName = systemName;
        Category = category;

        _nodesById = new Dictionary<string, MepNode>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            _nodesById[node.Id] = node;
        }

        var segmentList = segments.ToList();
        Segments = segmentList;

        _adjacencyList = new Dictionary<string, List<MepSegment>>(StringComparer.Ordinal);
        foreach (var nodeId in _nodesById.Keys)
        {
            _adjacencyList[nodeId] = [];
        }

        foreach (var segment in segmentList)
        {
            if (!_nodesById.ContainsKey(segment.StartNodeId))
            {
                throw new ArgumentException(
                    $"Segment '{segment.Id}' references non-existent start node '{segment.StartNodeId}'.",
                    nameof(segments));
            }

            if (!_nodesById.ContainsKey(segment.EndNodeId))
            {
                throw new ArgumentException(
                    $"Segment '{segment.Id}' references non-existent end node '{segment.EndNodeId}'.",
                    nameof(segments));
            }

            _adjacencyList[segment.StartNodeId].Add(segment);
            _adjacencyList[segment.EndNodeId].Add(segment);
        }

        Levels = levels is not null
            ? levels.OrderBy(level => level.ElevationFeet).ToList()
            : [];
    }

    /// <summary>
    ///     Gets the name of the MEP system.
    /// </summary>
    public string SystemName { get; }

    /// <summary>
    ///     Gets the hydraulic category of the system.
    /// </summary>
    public MepSystemCategory Category { get; }

    /// <summary>
    ///     Gets all nodes indexed by their identifier.
    /// </summary>
    public IReadOnlyDictionary<string, MepNode> Nodes => _nodesById;

    /// <summary>
    ///     Gets all pipe segments in the graph.
    /// </summary>
    public IReadOnlyList<MepSegment> Segments { get; }

    /// <summary>
    ///     Gets the building levels ordered by ascending elevation.
    /// </summary>
    public IReadOnlyList<LevelInfo> Levels { get; }

    /// <summary>
    ///     Retrieves a node by its identifier.
    /// </summary>
    [Pure]
    public MepNode GetNode(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            throw new ArgumentException("Node identifier cannot be null or whitespace.", nameof(nodeId));
        }

        if (!_nodesById.TryGetValue(nodeId, out var node))
        {
            throw new KeyNotFoundException($"Node '{nodeId}' was not found in the MEP graph.");
        }

        return node;
    }

    /// <summary>
    ///     Retrieves all pipe segments incident to the specified node.
    /// </summary>
    [Pure]
    public IReadOnlyList<MepSegment> GetConnectedSegments(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            throw new ArgumentException("Node identifier cannot be null or whitespace.", nameof(nodeId));
        }

        return _adjacencyList.TryGetValue(nodeId, out var connected)
            ? connected
            : [];
    }

    /// <summary>
    ///     Finds the nearest building level at or below the specified Z elevation.
    /// </summary>
    [Pure]
    public LevelInfo? FindAssociatedLevel(double elevationFeet)
    {
        if (Levels.Count == 0)
        {
            return null;
        }

        LevelInfo? candidate = null;
        foreach (var level in Levels)
        {
            if (level.ElevationFeet <= elevationFeet + 0.5)
            {
                candidate = level;
            }
        }

        return candidate ?? Levels[0];
    }
}
