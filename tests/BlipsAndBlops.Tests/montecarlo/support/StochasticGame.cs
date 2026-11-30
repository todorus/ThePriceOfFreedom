using BlipsAndBlops.MonteCarlo;

namespace BlipsAndBlops.Tests.montecarlo.support;

/// <summary>
/// A game whose transitions are random: gambling adds an unpredictable amount, holding adds nothing.
/// Only a search that threads one seeded random source through every transition repeats itself here.
/// </summary>
internal sealed class StochasticGame : IMonteCarloGame<int, string>
{
    internal const string Gamble = "gamble";
    internal const string Hold = "hold";

    private static readonly string[] Actions = [Gamble, Hold];

    public IReadOnlyList<string> LegalActions(int state) => Actions;

    public int Apply(int state, string action, Random random)
    {
        Assert.Contains(action, Actions);
        return action == Gamble ? state + random.Next(-4, 12) : state;
    }

    public bool IsTerminal(int state, int depth) => false;

    public double Evaluate(int state) => state;
}
