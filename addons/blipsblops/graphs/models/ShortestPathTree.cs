using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace BlipsAndBlops.Graphs;

/// <summary>An immutable record of every shortest path reached by a graph fill.</summary>
public sealed class ShortestPathTree<TNode, TTraversal> where TNode : notnull
{
    private readonly ImmutableDictionary<TNode, double> _costs;
    private readonly ImmutableDictionary<TNode, Predecessor<TNode, TTraversal>> _predecessors;
    private readonly IEqualityComparer<TNode> _comparer;

    public TNode Start { get; }
    public ImmutableList<TNode> ReachedNodes { get; }

    internal ShortestPathTree(
        TNode start,
        ImmutableDictionary<TNode, double> costs,
        ImmutableDictionary<TNode, Predecessor<TNode, TTraversal>> predecessors,
        ImmutableList<TNode> reachedNodes,
        IEqualityComparer<TNode> comparer)
    {
        Start = start;
        _costs = costs;
        _predecessors = predecessors;
        ReachedNodes = reachedNodes;
        _comparer = comparer;
    }

    public bool CanReach(TNode node) => _costs.ContainsKey(node);

    public bool TryGetCost(TNode node, out double cost) => _costs.TryGetValue(node, out cost);

    public double CostTo(TNode node) => _costs.TryGetValue(node, out var cost)
        ? cost
        : throw new KeyNotFoundException("The node was not reached by this fill.");

    /// <summary>
    /// The tree edge that reaches <paramref name="node"/>: the node it came from and the traversal
    /// used. False for the start and for unreached nodes. Lets callers fold values along shortest
    /// paths without materialising each path.
    /// </summary>
    public bool TryGetPredecessor(TNode node, out TNode previous, out TTraversal traversal)
    {
        if (_predecessors.TryGetValue(node, out var predecessor))
        {
            previous = predecessor.Node;
            traversal = predecessor.Edge.Traversal;
            return true;
        }
        previous = default!;
        traversal = default!;
        return false;
    }

    public PathfindingResult<TNode, TTraversal> PathTo(TNode destination)
    {
        if (!_costs.TryGetValue(destination, out var totalCost))
            return PathfindingResult<TNode, TTraversal>.Unreachable();

        var steps = ImmutableList.CreateBuilder<PathStep<TNode, TTraversal>>();
        var current = destination;
        while (!_comparer.Equals(current, Start))
        {
            if (!_predecessors.TryGetValue(current, out var predecessor))
                throw new InvalidOperationException("The shortest-path tree is internally inconsistent.");

            steps.Add(new PathStep<TNode, TTraversal>(
                current,
                predecessor.Edge.Traversal,
                predecessor.Edge.Cost));
            current = predecessor.Node;
        }

        steps.Reverse();
        return PathfindingResult<TNode, TTraversal>.Success(
            new Path<TNode, TTraversal>(Start, steps.ToImmutable(), totalCost));
    }
}

internal readonly record struct Predecessor<TNode, TTraversal>(
    TNode Node,
    WeightedEdge<TNode, TTraversal> Edge);
