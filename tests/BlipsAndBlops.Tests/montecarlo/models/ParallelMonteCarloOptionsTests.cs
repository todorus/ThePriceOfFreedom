using BlipsAndBlops.MonteCarlo;

namespace BlipsAndBlops.Tests.montecarlo.models;

public sealed class ParallelMonteCarloOptionsTests
{
    private static MonteCarloOptions Search(int iterations = 10, int seed = 7) =>
        new(iterations, maximumRolloutDepth: 3, explorationConstant: 1, seed);

    [Fact]
    public void WorkerCount_NeverExceedsTheIterationBudget()
    {
        var options = new ParallelMonteCarloOptions(Search(iterations: 3), degreeOfParallelism: 8);

        Assert.Equal(8, options.DegreeOfParallelism);
        Assert.Equal(3, options.WorkerCount);
        Assert.Equal(3, options.Search.Iterations);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void NonPositiveDegree_IsRejected(int degree)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ParallelMonteCarloOptions(Search(), degree));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ParallelMonteCarloOptions(Search(), 2) with { DegreeOfParallelism = degree });
    }

    [Fact]
    public void MissingSearchOptions_AreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ParallelMonteCarloOptions(null!));
        Assert.Throws<ArgumentNullException>(() => new ParallelMonteCarloOptions(Search()) with { Search = null! });
    }

    [Fact]
    public void DefaultDegree_UsesTheProcessorCount()
    {
        var options = new ParallelMonteCarloOptions(Search());

        Assert.Equal(Math.Max(1, Environment.ProcessorCount), options.DegreeOfParallelism);
        Assert.Equal(ParallelMonteCarloOptions.DefaultDegreeOfParallelism, options.DegreeOfParallelism);
    }

    [Fact]
    public void WorkerSeeds_AreRepeatableAndDistinct_AndTheFirstWorkerKeepsTheRootSeed()
    {
        var seeds = Enumerable.Range(0, 64).Select(index => ParallelMonteCarloOptions.WorkerSeed(1234, index)).ToArray();

        Assert.Equal(1234, seeds[0]);
        Assert.Equal(seeds.Length, seeds.Distinct().Count());
        Assert.Equal(seeds, Enumerable.Range(0, 64).Select(index => ParallelMonteCarloOptions.WorkerSeed(1234, index)));
        Assert.NotEqual(ParallelMonteCarloOptions.WorkerSeed(1, 1), ParallelMonteCarloOptions.WorkerSeed(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ParallelMonteCarloOptions.WorkerSeed(1, -1));
    }
}
