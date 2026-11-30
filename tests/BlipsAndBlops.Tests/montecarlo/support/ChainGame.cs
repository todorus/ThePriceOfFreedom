using BlipsAndBlops.MonteCarlo;

namespace BlipsAndBlops.Tests.montecarlo.support;

/// <summary>A walk of fixed length where one action scores and the other does not.</summary>
internal sealed class ChainGame(int horizon) : IMonteCarloGame<ChainGame.State, string>
{
    internal readonly record struct State(int Step, int Score);

    internal const string Advance = "advance";
    internal const string Waste = "waste";

    private static readonly string[] Actions = [Advance, Waste];
    private static readonly string[] None = [];

    public IReadOnlyList<string> LegalActions(State state) => state.Step >= horizon ? None : Actions;

    public State Apply(State state, string action, Random random)
    {
        Assert.Contains(action, LegalActions(state));
        return action == Advance
            ? new State(state.Step + 1, state.Score + 1)
            : new State(state.Step + 1, state.Score);
    }

    public bool IsTerminal(State state, int depth) => state.Step >= horizon;

    public double Evaluate(State state) => state.Score;
}
