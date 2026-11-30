using System;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>The outcome of one search: what it learned about every root action, and which it chose.</summary>
public sealed record MonteCarloResult<TAction>
{
    /// <summary>
    /// One entry per action that was legal at the root, in legal-action order. Actions the budget
    /// never reached are reported with zero visits rather than left out.
    /// </summary>
    public ImmutableList<MonteCarloActionStatistics<TAction>> RootActions { get; }

    /// <summary>Whether the search had anything to choose between. False at a terminal or actionless root.</summary>
    [MemberNotNullWhen(true, nameof(Best))]
    public bool HasDecision => Best is not null;

    /// <summary>The statistics of the chosen action, or null when there was no decision to make.</summary>
    public MonteCarloActionStatistics<TAction>? Best { get; }

    /// <summary>The chosen action. Throws when <see cref="HasDecision"/> is false.</summary>
    public TAction BestAction => Best is { } best
        ? best.Action
        : throw new InvalidOperationException("The search produced no decision.");

    private MonteCarloResult(
        ImmutableList<MonteCarloActionStatistics<TAction>> rootActions,
        MonteCarloActionStatistics<TAction>? best)
    {
        RootActions = rootActions;
        Best = best;
    }

    public bool TryGetBestAction([MaybeNullWhen(false)] out TAction action)
    {
        action = Best is { } best ? best.Action : default;
        return Best is not null;
    }

    /// <summary>A root that was terminal or had no legal action at all.</summary>
    public static MonteCarloResult<TAction> NoDecision { get; } =
        new(ImmutableList<MonteCarloActionStatistics<TAction>>.Empty, null);

    /// <summary>
    /// Picks the action backed by the most visits, breaking ties by mean score and then by
    /// legal-action order. Visits come first because they count how often selection kept returning
    /// to an action, which is less noisy than the mean of a handful of rollouts. The same rule
    /// decides a parallel shared-tree search's statistics.
    /// </summary>
    public static MonteCarloResult<TAction> Decide(ImmutableList<MonteCarloActionStatistics<TAction>> rootActions)
    {
        ArgumentNullException.ThrowIfNull(rootActions);
        if (rootActions.IsEmpty)
            return NoDecision;

        var best = rootActions[0];
        foreach (var candidate in rootActions)
        {
            if (candidate.Visits > best.Visits ||
                (candidate.Visits == best.Visits && candidate.MeanScore > best.MeanScore) ||
                (candidate.Visits == best.Visits &&
                 candidate.MeanScore == best.MeanScore &&
                 candidate.Order < best.Order))
                best = candidate;
        }

        return new MonteCarloResult<TAction>(rootActions, best);
    }
}
