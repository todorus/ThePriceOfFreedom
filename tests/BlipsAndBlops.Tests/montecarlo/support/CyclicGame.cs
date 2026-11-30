using BlipsAndBlops.MonteCarlo;

namespace BlipsAndBlops.Tests.montecarlo.support;

/// <summary>
/// A game that never ends and never distinguishes its actions: every state scores zero, so only the
/// search's own horizon and tie-breaking decide what happens.
/// </summary>
internal sealed class CyclicGame(int actionCount) : IMonteCarloGame<int, string>
{
    private readonly string[] _actions =
        Enumerable.Range(0, actionCount).Select(index => $"action{index}").ToArray();

    /// <summary>The deepest state the search ever scored, counted in applied actions.</summary>
    internal int DeepestEvaluatedStep { get; private set; }

    public IReadOnlyList<string> LegalActions(int state) => _actions;

    public int Apply(int state, string action, Random random)
    {
        Assert.Contains(action, _actions);
        return state + 1;
    }

    public bool IsTerminal(int state, int depth) => false;

    public double Evaluate(int state)
    {
        DeepestEvaluatedStep = Math.Max(DeepestEvaluatedStep, state);
        return 0;
    }
}
