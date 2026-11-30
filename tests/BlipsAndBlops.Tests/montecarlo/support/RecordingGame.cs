using BlipsAndBlops.MonteCarlo;

namespace BlipsAndBlops.Tests.montecarlo.support;

/// <summary>Watches another game: what the search applied, what it scored, and how often.</summary>
internal sealed class RecordingGame<TState, TAction>(IMonteCarloGame<TState, TAction> inner)
    : IMonteCarloGame<TState, TAction>
{
    internal List<TAction> AppliedActions { get; } = [];
    internal int Evaluations { get; private set; }

    /// <summary>Runs after each evaluation, with the number of evaluations so far.</summary>
    internal Action<int>? AfterEvaluate { get; init; }

    /// <summary>Replaces the inner game's score when set, to test how the search handles it.</summary>
    internal double? ScoreOverride { get; init; }

    public IReadOnlyList<TAction> LegalActions(TState state) => inner.LegalActions(state);

    public TState Apply(TState state, TAction action, Random random)
    {
        AppliedActions.Add(action);
        return inner.Apply(state, action, random);
    }

    public bool IsTerminal(TState state, int depth) => inner.IsTerminal(state, depth);

    public double Evaluate(TState state)
    {
        var score = ScoreOverride ?? inner.Evaluate(state);
        Evaluations++;
        AfterEvaluate?.Invoke(Evaluations);
        return score;
    }
}
