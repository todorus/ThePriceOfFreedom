using System;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>
/// The budget of a coordinator-owned shared-tree search: one <see cref="MonteCarloOptions"/>
/// describing the whole search, and how many rollout workers may share it.
/// </summary>
/// <remarks>
/// <see cref="MonteCarloOptions.Iterations"/> stays the <em>total</em> budget. Workers continuously
/// receive one rollout at a time, so asking for more workers never silently multiplies the thinking
/// effort. Every value is validated by its own initializer, like
/// <see cref="MonteCarloOptions"/>, so a <c>with</c> copy cannot slip past the checks.
/// </remarks>
public sealed record ParallelMonteCarloOptions
{
    private readonly MonteCarloOptions _search = null!;
    private readonly int _degreeOfParallelism;

    public ParallelMonteCarloOptions(MonteCarloOptions search)
        : this(search, DefaultDegreeOfParallelism)
    {
    }

    public ParallelMonteCarloOptions(MonteCarloOptions search, int degreeOfParallelism)
    {
        Search = search;
        DegreeOfParallelism = degreeOfParallelism;
    }

    /// <summary>One worker per processor the runtime reports, and never fewer than one.</summary>
    public static int DefaultDegreeOfParallelism => Math.Max(1, Environment.ProcessorCount);

    /// <summary>The shared tree's total budget and tuning, and the root of worker seeds.</summary>
    public MonteCarloOptions Search
    {
        get => _search;
        init
        {
            ArgumentNullException.ThrowIfNull(value, nameof(Search));
            _search = value;
        }
    }

    /// <summary>The most workers the search may run at once.</summary>
    public int DegreeOfParallelism
    {
        get => _degreeOfParallelism;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, nameof(DegreeOfParallelism));
            _degreeOfParallelism = value;
        }
    }

    /// <summary>
    /// How many workers actually run: never more than there are iterations, because a worker without
    /// an iteration would have nothing to search.
    /// </summary>
    public int WorkerCount => Math.Min(DegreeOfParallelism, Search.Iterations);

    /// <summary>
    /// The seed of one worker, derived from the root seed and the worker's index alone. The first
    /// worker keeps the root seed, so a single worker searches exactly as
    /// <see cref="MonteCarloTreeSearch{TState, TAction}"/> would. The rest are scrambled with a fixed
    /// mix rather than <see cref="HashCode"/>, which is randomized per process and would make a
    /// seeded search unrepeatable between runs.
    /// </summary>
    public static int WorkerSeed(int rootSeed, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index == 0)
            return rootSeed;

        // SplitMix64's finalizer over the root seed and index packed into one 64-bit value.
        unchecked
        {
            var mixed = ((ulong)(uint)rootSeed << 32 | (uint)index) + 0x9E3779B97F4A7C15UL;
            mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL;
            mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL;
            mixed ^= mixed >> 31;
            return (int)mixed;
        }
    }
}
