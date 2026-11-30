using BlipsAndBlops.MonteCarlo;

namespace BlipsAndBlops.Tests.montecarlo.support;

/// <summary>
/// A game that hands out brand-new action objects every time it is asked, with no value equality of
/// their own. Two workers therefore never hold the same instance of an action, and only a comparer
/// can tell that they chose the same thing.
/// </summary>
internal sealed class FreshInstanceGame(int actionCount) : IMonteCarloGame<int, FreshInstanceGame.Token>
{
    internal sealed class Token(string name)
    {
        internal string Name { get; } = name;
    }

    internal sealed class ByName : IEqualityComparer<Token>
    {
        public bool Equals(Token? left, Token? right) => left?.Name == right?.Name;
        public int GetHashCode(Token token) => token.Name.GetHashCode(StringComparison.Ordinal);
    }

    public IReadOnlyList<Token> LegalActions(int state) =>
        Enumerable.Range(0, actionCount).Select(index => new Token($"action{index}")).ToArray();

    public int Apply(int state, Token action, Random random) => state + action.Name.Length + random.Next(3);

    public bool IsTerminal(int state, int depth) => false;

    public double Evaluate(int state) => state;
}
