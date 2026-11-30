using System;
using System.Threading;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>
/// A single-threaded Monte Carlo tree search: it grows one tree from the root, guided by UCT, and
/// reports what it learned about every action available there.
/// </summary>
/// <remarks>
/// One search threads a single <see cref="Random"/> seeded from its options through expansion,
/// rollout, and the game's own transitions, so the same state and options always produce the same
/// result. It uses the same select/expand/reserve/complete core as the parallel coordinator.
/// </remarks>
public sealed class MonteCarloTreeSearch<TState, TAction> : IMonteCarloSearch<TState, TAction>
{
    private readonly IMonteCarloGame<TState, TAction> _game;

    public MonteCarloTreeSearch(IMonteCarloGame<TState, TAction> game)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
    }

    public MonteCarloResult<TAction> Search(
        TState root,
        MonteCarloOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        var tree = new MonteCarloSearchTree<TState, TAction>(_game, root, options);
        if (!tree.HasDecision)
            return MonteCarloResult<TAction>.NoDecision;

        var random = new Random(options.Seed);
        for (var iteration = 0; iteration < options.Iterations; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reservation = tree.Assign(random);
            try
            {
                var score = tree.RollOut(reservation.Rollout, random, cancellationToken);
                MonteCarloSearchTree<TState, TAction>.Complete(reservation, score);
            }
            catch
            {
                MonteCarloSearchTree<TState, TAction>.Abandon(reservation);
                throw;
            }
        }

        return tree.Result();
    }
}
