using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace BlipsAndBlops.Graphs;

/// <summary>
/// A graph with every edge of another turned around, over a known set of nodes. A search from a
/// goal through it finds the cost for every node to reach that goal, which a directed graph with
/// uneven costs (climbing up costing more than stepping down) cannot answer by searching forward.
/// </summary>
public sealed class ReverseGraph<TNode, TTraversal> : IWeightedGraph<TNode, TTraversal>
    where TNode : notnull
{
    private readonly IReadOnlyDictionary<TNode, ImmutableList<WeightedEdge<TNode, TTraversal>>> _edges;

    private ReverseGraph(IReadOnlyDictionary<TNode, ImmutableList<WeightedEdge<TNode, TTraversal>>> edges) =>
        _edges = edges;

    /// <summary>
    /// Reverses every edge <paramref name="forward"/> reports from each of <paramref name="nodes"/>.
    /// Edge lists keep the order the edges were found in: nodes in the given order, then each
    /// node's forward edges in order.
    /// </summary>
    public static ReverseGraph<TNode, TTraversal> Of(
        IEnumerable<TNode> nodes,
        IWeightedGraph<TNode, TTraversal> forward,
        IEqualityComparer<TNode>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(forward);
        var edges = new Dictionary<TNode, ImmutableList<WeightedEdge<TNode, TTraversal>>.Builder>(
            comparer ?? EqualityComparer<TNode>.Default);
        foreach (var node in nodes)
        {
            foreach (var edge in forward.GetEdges(node)
                                 ?? throw new InvalidOperationException("A graph cannot return a missing edge collection."))
            {
                if (!edges.TryGetValue(edge.Destination, out var incoming))
                    edges[edge.Destination] = incoming = ImmutableList.CreateBuilder<WeightedEdge<TNode, TTraversal>>();
                incoming.Add(new WeightedEdge<TNode, TTraversal>(node, edge.Cost, edge.Traversal));
            }
        }

        var frozen = new Dictionary<TNode, ImmutableList<WeightedEdge<TNode, TTraversal>>>(edges.Comparer);
        foreach (var (node, incoming) in edges)
            frozen[node] = incoming.ToImmutable();
        return new ReverseGraph<TNode, TTraversal>(frozen);
    }

    /// <summary>Every edge that led into <paramref name="node"/>, now leading out of it.</summary>
    public IEnumerable<WeightedEdge<TNode, TTraversal>> GetEdges(TNode node) =>
        _edges.TryGetValue(node, out var edges) ? edges : [];
}
