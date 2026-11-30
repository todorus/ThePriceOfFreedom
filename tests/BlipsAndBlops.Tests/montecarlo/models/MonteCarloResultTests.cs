using BlipsAndBlops.MonteCarlo;
using System.Collections.Immutable;

namespace BlipsAndBlops.Tests.montecarlo.models;

public sealed class MonteCarloResultTests
{
    private static ImmutableList<MonteCarloActionStatistics<string>> Statistics(
        params (string Action, int Visits, double TotalScore)[] entries) =>
        entries
            .Select((entry, order) => new MonteCarloActionStatistics<string>(
                entry.Action, order, entry.Visits, entry.TotalScore))
            .ToImmutableList();

    [Fact]
    public void MostVisited_WinsEvenWithALowerMean()
    {
        var result = MonteCarloResult<string>.Decide(Statistics(("patient", 10, 5), ("lucky", 2, 8)));

        Assert.Equal("patient", result.BestAction);
        Assert.True(result.HasDecision);
    }

    [Fact]
    public void EqualVisits_AreBrokenByMeanScore()
    {
        var result = MonteCarloResult<string>.Decide(Statistics(("poor", 4, 4), ("rich", 4, 12)));

        Assert.Equal("rich", result.BestAction);
    }

    [Fact]
    public void EqualVisitsAndMean_AreBrokenByLegalActionOrder()
    {
        var result = MonteCarloResult<string>.Decide(Statistics(("first", 4, 4), ("second", 4, 4)));

        Assert.Equal("first", result.BestAction);
        Assert.Equal(0, result.Best!.Order);
    }

    [Fact]
    public void NoStatistics_MeansNoDecision()
    {
        var result = MonteCarloResult<string>.Decide(ImmutableList<MonteCarloActionStatistics<string>>.Empty);

        Assert.Same(MonteCarloResult<string>.NoDecision, result);
        Assert.False(result.TryGetBestAction(out var action));
        Assert.Null(action);
    }

    [Fact]
    public void MeanScore_IsZeroUntilAnActionIsVisited()
    {
        var unvisited = new MonteCarloActionStatistics<string>("never", 3, 0, 0);

        Assert.Equal(0, unvisited.MeanScore);
    }
}
