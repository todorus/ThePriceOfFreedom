using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace BlipsAndBlops.Graphs;

public static class Dijkstra
{
    public static ShortestPathTree<TNode, TTraversal> Fill<TNode, TTraversal>(
        TNode start,
        IWeightedGraph<TNode, TTraversal> graph,
        IEqualityComparer<TNode>? comparer = null)
        where TNode : notnull
    {
        ArgumentNullException.ThrowIfNull(graph);
        comparer ??= EqualityComparer<TNode>.Default;

        var costs = new Dictionary<TNode, double>(comparer) { [start] = 0 };
        var predecessors = new Dictionary<TNode, Predecessor<TNode, TTraversal>>(comparer);
        var reached = new List<TNode> { start };
        var frontier = new PriorityQueue<FrontierEntry<TNode>, (double Cost, long Sequence)>();
        var sequence = 0L;
        frontier.Enqueue(new FrontierEntry<TNode>(start, 0), (0, sequence++));

        while (frontier.TryDequeue(out var current, out _))
        {
            if (!costs.TryGetValue(current.Node, out var currentBest) || current.Cost > currentBest)
                continue;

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

                if (!costs.ContainsKey(edge.Destination))
                    reached.Add(edge.Destination);
                costs[edge.Destination] = candidateCost;
                predecessors[edge.Destination] = new Predecessor<TNode, TTraversal>(current.Node, edge);
                frontier.Enqueue(
                    new FrontierEntry<TNode>(edge.Destination, candidateCost),
                    (candidateCost, sequence++));
            }
        }

        return new ShortestPathTree<TNode, TTraversal>(
            start,
            costs.ToImmutableDictionary(comparer),
            predecessors.ToImmutableDictionary(comparer),
            reached.ToImmutableList(),
            comparer);
    }

    /// <summary>
    /// The cheapest cost from any of <paramref name="sources"/> to every node they reach, each source
    /// starting at zero. No source reaches nothing. Ties settle in the order nodes were first
    /// reached, which fixes the costs themselves regardless.
    /// </summary>
    public static ImmutableDictionary<TNode, double> FillCosts<TNode, TTraversal>(
        IEnumerable<TNode> sources,
        IWeightedGraph<TNode, TTraversal> graph,
        IEqualityComparer<TNode>? comparer = null)
        where TNode : notnull
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(graph);
        comparer ??= EqualityComparer<TNode>.Default;

        var costs = new Dictionary<TNode, double>(comparer);
        var frontier = new PriorityQueue<FrontierEntry<TNode>, (double Cost, long Sequence)>();
        var sequence = 0L;
        foreach (var source in sources)
        {
            if (source is null)
                throw new ArgumentException("Sources cannot contain a missing node.", nameof(sources));
            if (!costs.TryAdd(source, 0))
                continue;
            frontier.Enqueue(new FrontierEntry<TNode>(source, 0), (0, sequence++));
        }

        while (frontier.TryDequeue(out var current, out _))
        {
            if (current.Cost > costs[current.Node])
                continue;
            var edges = graph.GetEdges(current.Node)
                ?? throw new InvalidOperationException("A graph cannot return a missing edge collection.");
            foreach (var edge in edges)
            {
                if (edge.Destination is null)
                    throw new InvalidOperationException("A graph edge requires a destination.");
                ValidateEdgeCost(edge.Cost);
                var candidateCost = current.Cost + edge.Cost;
                if (!double.IsFinite(candidateCost))
                    throw new InvalidOperationException("The cumulative path cost must be finite.");
                if (costs.TryGetValue(edge.Destination, out var knownCost) && candidateCost >= knownCost)
                    continue;
                costs[edge.Destination] = candidateCost;
                frontier.Enqueue(new FrontierEntry<TNode>(edge.Destination, candidateCost), (candidateCost, sequence++));
            }
        }

        return costs.ToImmutableDictionary(comparer);
    }

    private static void ValidateEdgeCost(double cost)
    {
        if (!double.IsFinite(cost) || cost <= 0)
            throw new InvalidOperationException("A graph edge cost must be finite and greater than zero.");
    }

    private readonly record struct FrontierEntry<TNode>(TNode Node, double Cost);
}
