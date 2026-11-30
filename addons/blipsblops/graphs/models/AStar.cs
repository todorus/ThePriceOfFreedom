using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace BlipsAndBlops.Graphs;

public static class AStar
{
    public static PathfindingResult<TNode, TTraversal> FindPath<TNode, TTraversal>(
        TNode start,
        TNode goal,
        IWeightedGraph<TNode, TTraversal> graph,
        IPathScorer<TNode> scorer,
        IEqualityComparer<TNode>? comparer = null)
        where TNode : notnull
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(scorer);

        comparer ??= EqualityComparer<TNode>.Default;
        if (comparer.Equals(start, goal))
            return PathfindingResult<TNode, TTraversal>.Success(
                new Path<TNode, TTraversal>(start, [], 0));

        var costs = new Dictionary<TNode, double>(comparer) { [start] = 0 };
        var predecessors = new Dictionary<TNode, Predecessor<TNode, TTraversal>>(comparer);
        var frontier = new PriorityQueue<FrontierEntry<TNode>, (double Score, long Sequence)>();
        var sequence = 0L;

        frontier.Enqueue(
            new FrontierEntry<TNode>(start, 0),
            (ValidateEstimate(scorer.Estimate(start, goal)), sequence++));

        while (frontier.TryDequeue(out var current, out _))
        {
            if (!costs.TryGetValue(current.Node, out var currentBest) || current.Cost > currentBest)
                continue;

            if (comparer.Equals(current.Node, goal))
                return Reconstruct(start, goal, currentBest, predecessors, comparer);

            var edges = graph.GetEdges(current.Node)
                ?? throw new InvalidOperationException("A graph cannot return a missing edge collection.");

            foreach (var edge in edges)
            {
                if (edge.Destination is null)
                    throw new InvalidOperationException("A graph edge requires a destination.");
                ValidateEdgeCost(edge.Cost);

                var candidateCost = currentBest + edge.Cost;
                if (!double.IsFinite(candidateCost))
                    throw new InvalidOperationException("The cumulative path cost must be finite.");
                if (costs.TryGetValue(edge.Destination, out var knownCost) && candidateCost >= knownCost)
                    continue;

                costs[edge.Destination] = candidateCost;
                predecessors[edge.Destination] = new Predecessor<TNode, TTraversal>(current.Node, edge);

                var estimate = ValidateEstimate(scorer.Estimate(edge.Destination, goal));
                frontier.Enqueue(
                    new FrontierEntry<TNode>(edge.Destination, candidateCost),
                    (candidateCost + estimate, sequence++));
            }
        }

        return PathfindingResult<TNode, TTraversal>.Unreachable();
    }

    private static PathfindingResult<TNode, TTraversal> Reconstruct<TNode, TTraversal>(
        TNode start,
        TNode goal,
        double totalCost,
        Dictionary<TNode, Predecessor<TNode, TTraversal>> predecessors,
        IEqualityComparer<TNode> comparer)
        where TNode : notnull
    {
        var steps = ImmutableList.CreateBuilder<PathStep<TNode, TTraversal>>();
        var current = goal;

        while (!comparer.Equals(current, start))
        {
            var predecessor = predecessors[current];
            steps.Add(new PathStep<TNode, TTraversal>(
                current,
                predecessor.Edge.Traversal,
                predecessor.Edge.Cost));
            current = predecessor.Node;
        }

        steps.Reverse();
        return PathfindingResult<TNode, TTraversal>.Success(
            new Path<TNode, TTraversal>(start, steps.ToImmutable(), totalCost));
    }

    private static double ValidateEstimate(double estimate)
    {
        if (!double.IsFinite(estimate) || estimate < 0)
            throw new InvalidOperationException("A path estimate must be finite and non-negative.");
        return estimate;
    }

    private static void ValidateEdgeCost(double cost)
    {
        if (!double.IsFinite(cost) || cost <= 0)
            throw new InvalidOperationException("A graph edge cost must be finite and greater than zero.");
    }

    private readonly record struct FrontierEntry<TNode>(TNode Node, double Cost);

    private readonly record struct Predecessor<TNode, TTraversal>(
        TNode Node,
        WeightedEdge<TNode, TTraversal> Edge);
}
