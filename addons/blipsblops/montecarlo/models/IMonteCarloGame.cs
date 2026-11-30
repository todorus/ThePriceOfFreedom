using System;
using System.Collections.Generic;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>
/// The problem a <see cref="MonteCarloTreeSearch{TState, TAction}"/> plans over: an immutable state,
/// a finite set of actions per state, and a scalar score the search maximises.
/// </summary>
/// <remarks>
/// Implementations must be pure and stateless with respect to the search: every transition is
/// expressed by returning a new state, and the only randomness is the supplied <see cref="Random"/>.
/// The search never clones a state, so a mutable state that <see cref="Apply"/> edits in place will
/// corrupt every node already recorded in the tree.
/// </remarks>
public interface IMonteCarloGame<TState, TAction>
{
    /// <summary>
    /// Every action legal in <paramref name="state"/>, in a stable order. That order is the search's
    /// tie-breaker, so it must depend only on the state and never on hash iteration order.
    /// </summary>
    IReadOnlyList<TAction> LegalActions(TState state);

    /// <summary>
    /// Applies one action returned by <see cref="LegalActions"/> and returns the resulting state.
    /// Stochastic transitions draw from <paramref name="random"/> rather than an ambient source, so
    /// a seeded search stays reproducible.
    /// </summary>
    TState Apply(TState state, TAction action, Random random);

    /// <summary>
    /// Whether the episode ends at <paramref name="state"/>, reached <paramref name="depth"/> actions
    /// after the search root. The depth argument lets a game end an episode on its own horizon
    /// without carrying a step counter inside its state.
    /// </summary>
    bool IsTerminal(TState state, int depth);

    /// <summary>
    /// Scores a state from the planning player's point of view. Higher is better, and the value must
    /// be finite: the search rejects NaN and infinity rather than propagating them into the tree.
    /// </summary>
    double Evaluate(TState state);
}
