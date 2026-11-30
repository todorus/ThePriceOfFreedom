namespace InteractiveFiction.Roads.Models;

/// <summary>A road network was asked about a node it does not hold.</summary>
public sealed class UnknownRoadNodeException(RoadNodeId node)
    : Exception($"The road network has no node \"{node}\".")
{
    public RoadNodeId Node { get; } = node;
}

/// <summary>A node was added with an id the road network already holds.</summary>
public sealed class DuplicateRoadNodeException(RoadNodeId node)
    : Exception($"The road network already has a node \"{node}\".")
{
    public RoadNodeId Node { get; } = node;
}
