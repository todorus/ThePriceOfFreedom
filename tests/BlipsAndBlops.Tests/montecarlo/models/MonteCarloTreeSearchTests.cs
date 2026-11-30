using BlipsAndBlops.MonteCarlo;
using BlipsAndBlops.Tests.montecarlo.support;

namespace BlipsAndBlops.Tests.montecarlo.models;

public sealed class MonteCarloTreeSearchTests
{
    private static MonteCarloOptions Options(
        int iterations = 100,
        int maximumRolloutDepth = 4,
        double explorationConstant = 1,
        int seed = 7) =>
        new(iterations, maximumRolloutDepth, explorationConstant, seed);

    [Fact]
    public void SameSeed_ProducesTheSameStatisticsAndDecision()
    {
        var options = Options(iterations: 150, maximumRolloutDepth: 5, explorationConstant: 2, seed: 1234);

        var first = new MonteCarloTreeSearch<int, string>(new StochasticGame()).Search(0, options, TestContext.Current.CancellationToken);
        var second = new MonteCarloTreeSearch<int, string>(new StochasticGame()).Search(0, options, TestContext.Current.CancellationToken);

        Assert.Equal(first.RootActions, second.RootActions);
        Assert.Equal(first.BestAction, second.BestAction);
    }

    [Fact]
    public void ForcedWinningAction_LeadsOnBothVisitsAndMean()
    {
        var search = new MonteCarloTreeSearch<ChainGame.State, string>(new ChainGame(horizon: 5));

        var result = search.Search(
            new ChainGame.State(0, 0),
            Options(iterations: 300, maximumRolloutDepth: 5, explorationConstant: 2, seed: 99),
            TestContext.Current.CancellationToken);

        var advance = result.RootActions.Single(action => action.Action == ChainGame.Advance);
        var waste = result.RootActions.Single(action => action.Action == ChainGame.Waste);
        Assert.True(advance.Visits > waste.Visits, $"{advance.Visits} visits should beat {waste.Visits}");
        Assert.True(advance.MeanScore > waste.MeanScore);
        Assert.Equal(ChainGame.Advance, result.BestAction);
    }

    [Fact]
    public void RootStatistics_ReportEveryLegalActionOnceInOrder()
    {
        var game = new CyclicGame(actionCount: 6);

        var result = new MonteCarloTreeSearch<int, string>(game)
            .Search(0, Options(iterations: 3, maximumRolloutDepth: 4, seed: 5), TestContext.Current.CancellationToken);

        Assert.Equal(game.LegalActions(0), result.RootActions.Select(action => action.Action));
        Assert.Equal(Enumerable.Range(0, 6), result.RootActions.Select(action => action.Order));
        Assert.Equal(3, result.RootActions.Sum(action => action.Visits));
        Assert.Contains(result.RootActions, action => action is { Visits: 0, TotalScore: 0, MeanScore: 0 });
    }

    [Fact]
    public void Search_OnlyEverAppliesActionsTheGameOffered()
    {
        var game = new RecordingGame<ChainGame.State, string>(new ChainGame(horizon: 4));

        var result = new MonteCarloTreeSearch<ChainGame.State, string>(game)
            .Search(new ChainGame.State(0, 0), Options(iterations: 50, seed: 3), TestContext.Current.CancellationToken);

        Assert.True(result.HasDecision);
        Assert.NotEmpty(game.AppliedActions);
        Assert.All(game.AppliedActions, action => Assert.Contains(action, new[] { ChainGame.Advance, ChainGame.Waste }));
    }

    [Fact]
    public void TerminalRoot_ReturnsNoDecision()
    {
        var result = new MonteCarloTreeSearch<ChainGame.State, string>(new ChainGame(horizon: 0))
            .Search(new ChainGame.State(0, 0), Options(), TestContext.Current.CancellationToken);

        Assert.False(result.HasDecision);
        Assert.Empty(result.RootActions);
        Assert.False(result.TryGetBestAction(out _));
        Assert.Throws<InvalidOperationException>(() => result.BestAction);
    }

    [Fact]
    public void RootWithoutLegalActions_ReturnsNoDecision()
    {
        var result = new MonteCarloTreeSearch<int, string>(new CyclicGame(actionCount: 0))
            .Search(0, Options(), TestContext.Current.CancellationToken);

        Assert.False(result.HasDecision);
        Assert.Empty(result.RootActions);
    }

    [Fact]
    public void EndlessGame_StopsAtTheConfiguredRolloutDepth()
    {
        var game = new CyclicGame(actionCount: 2);

        new MonteCarloTreeSearch<int, string>(game)
            .Search(0, Options(iterations: 20, maximumRolloutDepth: 4, seed: 11), TestContext.Current.CancellationToken);

        Assert.Equal(4, game.DeepestEvaluatedStep);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(7919)]
    public void IndistinguishableActions_AreDecidedByLegalActionOrder(int seed)
    {
        var result = new MonteCarloTreeSearch<int, string>(new CyclicGame(actionCount: 3))
            .Search(0, Options(iterations: 10, maximumRolloutDepth: 3, seed: seed), TestContext.Current.CancellationToken);

        Assert.Equal("action0", result.BestAction);
        Assert.Equal(0, result.Best!.Order);
    }

    [Fact]
    public void Cancellation_StopsWithinOneIteration()
    {
        using var cancellation = new CancellationTokenSource();
        var game = new RecordingGame<int, string>(new CyclicGame(actionCount: 2))
        {
            AfterEvaluate = evaluations =>
            {
                if (evaluations == 5)
                    cancellation.Cancel();
            },
        };
        var search = new MonteCarloTreeSearch<int, string>(game);

        Assert.ThrowsAny<OperationCanceledException>(
            () => search.Search(0, Options(iterations: 500, maximumRolloutDepth: 3), cancellation.Token));
        Assert.Equal(5, game.Evaluations);
    }

    [Fact]
    public void AlreadyCancelledSearch_NeverTouchesTheGame()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var game = new RecordingGame<int, string>(new CyclicGame(actionCount: 2));

        Assert.ThrowsAny<OperationCanceledException>(
            () => new MonteCarloTreeSearch<int, string>(game).Search(0, Options(), cancellation.Token));
        Assert.Empty(game.AppliedActions);
        Assert.Equal(0, game.Evaluations);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonFiniteEvaluation_IsRejected(double score)
    {
        var game = new RecordingGame<int, string>(new CyclicGame(actionCount: 2)) { ScoreOverride = score };
        var search = new MonteCarloTreeSearch<int, string>(game);

        Assert.Throws<InvalidOperationException>(() => search.Search(0, Options(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void MissingGameAndOptions_AreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new MonteCarloTreeSearch<int, string>(null!));
        Assert.Throws<ArgumentNullException>(
            () => new MonteCarloTreeSearch<int, string>(new CyclicGame(actionCount: 2)).Search(0, null!, TestContext.Current.CancellationToken));
    }
}
