using BlipsAndBlops.MonteCarlo;

namespace BlipsAndBlops.Tests.montecarlo.models;

public sealed class MonteCarloOptionsTests
{
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(-1, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, -1, 1)]
    [InlineData(1, 1, -0.5)]
    [InlineData(1, 1, double.NaN)]
    [InlineData(1, 1, double.PositiveInfinity)]
    public void UnusableBudgetsAndConstants_AreRejected(
        int iterations,
        int maximumRolloutDepth,
        double explorationConstant)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new MonteCarloOptions(iterations, maximumRolloutDepth, explorationConstant, seed: 1));
    }

    [Fact]
    public void ValidationAlsoCoversCopies()
    {
        var options = new MonteCarloOptions(iterations: 10, maximumRolloutDepth: 3, explorationConstant: 1, seed: 1);

        Assert.Equal(10, (options with { Iterations = 10 }).Iterations);
        Assert.Throws<ArgumentOutOfRangeException>(() => options with { Iterations = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => options with { ExplorationConstant = double.NaN });
    }

    [Fact]
    public void ZeroExplorationIsAllowed_ForAPurelyGreedySearch()
    {
        var options = new MonteCarloOptions(iterations: 1, maximumRolloutDepth: 1, explorationConstant: 0, seed: 0);

        Assert.Equal(0, options.ExplorationConstant);
    }
}
