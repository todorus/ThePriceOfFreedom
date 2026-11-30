namespace InteractiveFiction.Roads.Models;

/// <summary>
/// A road between two nodes. Roads have no direction: the player can drive either way, so a road from
/// <c>A</c> to <c>B</c> is the same road as one from <c>B</c> to <c>A</c> (see <see cref="Connects"/>).
/// </summary>
public sealed record Road(RoadNodeId A, RoadNodeId B)
{
    /// <summary>Whether the road runs between the two nodes, in either direction.</summary>
    public bool Connects(RoadNodeId first, RoadNodeId second) =>
        (A == first && B == second) || (A == second && B == first);

    /// <summary>Whether the road starts or ends at the node.</summary>
    public bool Touches(RoadNodeId node) => A == node || B == node;

    /// <summary>The node at the other end of the road from <paramref name="node"/>.</summary>
    /// <exception cref="ArgumentException">The road does not touch the node.</exception>
    public RoadNodeId Other(RoadNodeId node) =>
        node == A ? B
        : node == B ? A
        : throw new ArgumentException($"Road {A}–{B} does not touch node \"{node}\".", nameof(node));
}
