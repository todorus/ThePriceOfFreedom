using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>
/// The coordinator-owned part of a Monte Carlo search. Callers serialize assignment and completion;
/// rollout workers receive snapshots and never touch the tree.
/// </summary>
internal sealed class MonteCarloSearchTree<TState, TAction>
{
    private readonly IMonteCarloGame<TState, TAction> _game;
    private readonly MonteCarloOptions _options;

    internal MonteCarloNode<TState, TAction> Root { get; }
    internal bool HasDecision => !Root.IsTerminal && Root.LegalActions.Count > 0;

    internal MonteCarloSearchTree(
        IMonteCarloGame<TState, TAction> game,
        TState root,
        MonteCarloOptions options)
    {
        _game = game;
        _options = options;
        Root = Node(root, 0, null, -1);
    }

    /// <summary>Selects, expands, and reserves one path before exposing its rollout snapshot.</summary>
    internal Reservation Assign(Random random)
    {
        var node = Select(Root);
        node = Expand(node, random);
        for (var current = node; current is not null; current = current.Parent)
            current.Reserve();

        return new Reservation(node, new RolloutAssignment(
            node.State,
            node.Depth,
            node.IsTerminal,
            node.LegalActions));
    }

    /// <summary>Releases a reservation and incorporates its completed score into the selected path.</summary>
    internal static void Complete(Reservation reservation, double score)
    {
        for (var current = reservation.Node; current is not null; current = current.Parent)
            current.Complete(score);
    }

    /// <summary>Releases a reservation whose rollout did not produce a usable score.</summary>
    internal static void Abandon(Reservation reservation)
    {
        for (var current = reservation.Node; current is not null; current = current.Parent)
            current.Abandon();
    }

    /// <summary>Plays random actions from an immutable assignment snapshot to the horizon.</summary>
    internal double RollOut(
        RolloutAssignment assignment,
        Random random,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = assignment.State;
        var depth = assignment.Depth;
        var terminal = assignment.IsTerminal;
        var actions = assignment.LegalActions;

        while (!terminal && depth < _options.MaximumRolloutDepth && actions.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            state = _game.Apply(state, actions[random.Next(actions.Count)], random);
            depth++;
            terminal = _game.IsTerminal(state, depth);
            actions = terminal || depth >= _options.MaximumRolloutDepth ? [] : LegalActions(state);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var score = _game.Evaluate(state);
        if (!double.IsFinite(score))
            throw new InvalidOperationException(
                $"The game evaluated a state as {score}. A Monte Carlo score must be a finite number.");
        return score;
    }

    internal MonteCarloResult<TAction> Result() =>
        HasDecision
            ? MonteCarloResult<TAction>.Decide(RootStatistics())
            : MonteCarloResult<TAction>.NoDecision;

    private MonteCarloNode<TState, TAction> Select(MonteCarloNode<TState, TAction> node)
    {
        var estimate = node.MeanScore;
        while (CanGrow(node) && node.UntriedActions.Count == 0 && node.Children.Count > 0)
        {
            var best = node.Children[0];
            var bestValue = Uct(node, best, estimate);
            foreach (var child in node.Children)
            {
                var value = Uct(node, child, estimate);
                if (value > bestValue || (value == bestValue && child.Order < best.Order))
                {
                    best = child;
                    bestValue = value;
                }
            }

            estimate = Estimate(best, estimate);
            node = best;
        }

        return node;
    }

    private MonteCarloNode<TState, TAction> Expand(
        MonteCarloNode<TState, TAction> node,
        Random random)
    {
        if (!CanGrow(node) || node.UntriedActions.Count == 0)
            return node;

        var picked = random.Next(node.UntriedActions.Count);
        var order = node.UntriedActions[picked];
        node.UntriedActions.RemoveAt(picked);

        var state = _game.Apply(node.State, node.LegalActions[order], random);
        var child = Node(state, node.Depth + 1, node, order);
        node.Children.Add(child);
        return child;
    }

    private ImmutableList<MonteCarloActionStatistics<TAction>> RootStatistics()
    {
        var visited = new Dictionary<int, MonteCarloNode<TState, TAction>>();
        foreach (var child in Root.Children)
            visited[child.Order] = child;

        var statistics = ImmutableList.CreateBuilder<MonteCarloActionStatistics<TAction>>();
        for (var order = 0; order < Root.LegalActions.Count; order++)
        {
            statistics.Add(visited.TryGetValue(order, out var child)
                ? new MonteCarloActionStatistics<TAction>(
                    Root.LegalActions[order], order, child.Visits, child.TotalScore)
                : new MonteCarloActionStatistics<TAction>(Root.LegalActions[order], order, 0, 0));
        }

        return statistics.ToImmutable();
    }

    private bool CanGrow(MonteCarloNode<TState, TAction> node) =>
        !node.IsTerminal && node.Depth < _options.MaximumRolloutDepth;

    private double Uct(
        MonteCarloNode<TState, TAction> parent,
        MonteCarloNode<TState, TAction> child,
        double parentEstimate) =>
        Estimate(child, parentEstimate) + (_options.ExplorationConstant *
            Math.Sqrt(Math.Log(parent.ReservedVisits) / child.ReservedVisits));

    /// <summary>
    /// The node's mean with every pending visit scored at its parent's estimate. A rollout still in
    /// flight is neither a loss nor a win yet, so it must not drag its action towards zero: a worker
    /// stalled by a loaded machine can hold its reservation for most of a search. Without pending
    /// visits this is exactly the completed mean, so a sequential search is unchanged.
    /// </summary>
    private static double Estimate(MonteCarloNode<TState, TAction> node, double parentEstimate) =>
        node.ReservedVisits == 0
            ? parentEstimate
            : (node.TotalScore + (node.PendingVisits * parentEstimate)) / node.ReservedVisits;

    private MonteCarloNode<TState, TAction> Node(
        TState state,
        int depth,
        MonteCarloNode<TState, TAction>? parent,
        int order)
    {
        var terminal = _game.IsTerminal(state, depth);
        return new MonteCarloNode<TState, TAction>(
            state,
            depth,
            parent,
            order,
            terminal ? [] : LegalActions(state),
            terminal);
    }

    private IReadOnlyList<TAction> LegalActions(TState state) =>
        _game.LegalActions(state) ??
        throw new InvalidOperationException("The game returned no legal-action list. Return an empty list instead of null.");

    internal sealed record Reservation(
        MonteCarloNode<TState, TAction> Node,
        RolloutAssignment Rollout);

    internal sealed record RolloutAssignment(
        TState State,
        int Depth,
        bool IsTerminal,
        IReadOnlyList<TAction> LegalActions);
}
