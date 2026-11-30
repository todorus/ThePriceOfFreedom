using System;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>The deterministic budget and tuning of one Monte Carlo search.</summary>
/// <remarks>
/// Every value is validated by its own initializer rather than by the constructor alone, so a
/// <c>with</c> copy cannot slip an unusable budget past the checks.
/// </remarks>
public sealed record MonteCarloOptions
{
    private readonly int _iterations;
    private readonly int _maximumRolloutDepth;
    private readonly double _explorationConstant;

    public MonteCarloOptions(
        int iterations,
        int maximumRolloutDepth,
        double explorationConstant,
        int seed)
    {
        Iterations = iterations;
        MaximumRolloutDepth = maximumRolloutDepth;
        ExplorationConstant = explorationConstant;
        Seed = seed;
    }

    /// <summary>
    /// How many select/expand/roll-out/backpropagate passes to run. The budget is a number of
    /// iterations rather than a wall-clock duration, so the same options always produce the same
    /// result, on any machine and under any load.
    /// </summary>
    public int Iterations
    {
        get => _iterations;
        init => _iterations = Positive(value, nameof(Iterations));
    }

    /// <summary>
    /// The furthest an episode may run from the search root, counted in applied actions. It bounds
    /// games that are never terminal, and it is the horizon of the plan.
    /// </summary>
    public int MaximumRolloutDepth
    {
        get => _maximumRolloutDepth;
        init => _maximumRolloutDepth = Positive(value, nameof(MaximumRolloutDepth));
    }

    /// <summary>
    /// The weight of the exploration term in UCT. It is added to mean scores, so it has to be tuned
    /// to the range the game's evaluator actually returns: the textbook constant assumes rewards in
    /// [0, 1], and an evaluator that scores in whole units needs a proportionally larger constant or
    /// one unlucky first rollout will bury a good action for the rest of the budget.
    /// </summary>
    public double ExplorationConstant
    {
        get => _explorationConstant;
        init
        {
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(
                    nameof(ExplorationConstant),
                    value,
                    "The exploration constant must be a finite, non-negative number.");
            _explorationConstant = value;
        }
    }

    /// <summary>Seeds the single random source the search threads through the game.</summary>
    public int Seed { get; init; }

    private static int Positive(int value, string name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, name);
        return value;
    }
}
