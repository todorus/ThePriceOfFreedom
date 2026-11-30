using System.Collections.Generic;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>One state in the search tree, with the statistics gathered behind it.</summary>
internal sealed class MonteCarloNode<TState, TAction>
{
    internal TState State { get; }

    /// <summary>How many actions separate this state from the search root.</summary>
    internal int Depth { get; }

    internal MonteCarloNode<TState, TAction>? Parent { get; }

    /// <summary>This node's index in its parent's legal-action list, or -1 at the root.</summary>
    internal int Order { get; }

    internal IReadOnlyList<TAction> LegalActions { get; }
    internal bool IsTerminal { get; }

    /// <summary>Indices into <see cref="LegalActions"/> that no child has been created for yet.</summary>
    internal List<int> UntriedActions { get; }

    internal List<MonteCarloNode<TState, TAction>> Children { get; } = [];

    internal int Visits { get; private set; }
    internal int PendingVisits { get; private set; }
    internal int ReservedVisits => Visits + PendingVisits;
    internal double TotalScore { get; private set; }
    internal double MeanScore => Visits == 0 ? 0 : TotalScore / Visits;

    internal MonteCarloNode(
        TState state,
        int depth,
        MonteCarloNode<TState, TAction>? parent,
        int order,
        IReadOnlyList<TAction> legalActions,
        bool isTerminal)
    {
        State = state;
        Depth = depth;
        Parent = parent;
        Order = order;
        LegalActions = legalActions;
        IsTerminal = isTerminal;
        UntriedActions = [];
        if (!isTerminal)
        {
            for (var index = 0; index < legalActions.Count; index++)
                UntriedActions.Add(index);
        }
    }

    internal void Reserve() => PendingVisits++;

    internal void Complete(double score)
    {
        PendingVisits--;
        Visits++;
        TotalScore += score;
    }

    internal void Abandon() => PendingVisits--;
}
