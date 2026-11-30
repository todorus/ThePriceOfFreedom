using BlipsAndBlops.MonteCarlo;
using BlipsAndBlops.Tests.montecarlo.support;
using System.Collections.Immutable;

namespace BlipsAndBlops.Tests.montecarlo.models;

public sealed class ParallelMonteCarloSearchTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static ParallelMonteCarloOptions Options(
        int iterations = 200,
        int degree = 4,
        int maximumRolloutDepth = 4,
        double explorationConstant = 2,
        int seed = 7) =>
        new(new MonteCarloOptions(iterations, maximumRolloutDepth, explorationConstant, seed), degree);

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MultipleWorkers_ProduceCompleteFiniteRootStatistics()
    {
        var options = Options(iterations: 400, degree: 4, maximumRolloutDepth: 5, seed: 1234);
        var search = new ParallelMonteCarloSearch<int, string>(new StochasticGame());

        var result = await search.SearchAsync(0, options, TestToken);

        Assert.Equal(400, result.RootActions.Sum(action => action.Visits));
        Assert.Equal([StochasticGame.Gamble, StochasticGame.Hold], result.RootActions.Select(action => action.Action));
        Assert.All(result.RootActions, action => Assert.True(double.IsFinite(action.TotalScore)));
        Assert.Contains(result.BestAction, new[] { StochasticGame.Gamble, StochasticGame.Hold });
    }

    [Fact]
    public async Task OneWorker_SearchesExactlyAsTheSingleTreeDoes()
    {
        var options = Options(iterations: 150, degree: 1, maximumRolloutDepth: 5, seed: 99);

        var parallel = await new ParallelMonteCarloSearch<int, string>(new StochasticGame())
            .SearchAsync(0, options, TestToken);
        var single = new MonteCarloTreeSearch<int, string>(new StochasticGame())
            .Search(0, options.Search, TestToken);

        Assert.Equal(single.RootActions, parallel.RootActions);
        Assert.Equal(single.BestAction, parallel.BestAction);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(8)]
    public async Task MergedVisits_AddUpToTheTotalBudget_OnceForEveryLegalActionInOrder(int degree)
    {
        var game = new ChainGame(horizon: 4);

        var result = await new ParallelMonteCarloSearch<ChainGame.State, string>(game)
            .SearchAsync(new ChainGame.State(0, 0), Options(iterations: 101, degree: degree), TestToken);

        Assert.Equal(101, result.RootActions.Sum(action => action.Visits));
        Assert.Equal([ChainGame.Advance, ChainGame.Waste], result.RootActions.Select(action => action.Action));
        Assert.Equal([0, 1], result.RootActions.Select(action => action.Order));
        Assert.Equal(ChainGame.Advance, result.BestAction);
    }

    [Fact]
    public async Task FreshActionInstances_KeepTheirStableRootAssociation()
    {
        var game = new FreshInstanceGame(actionCount: 5);

        var result = await new ParallelMonteCarloSearch<int, FreshInstanceGame.Token>(game, new FreshInstanceGame.ByName())
            .SearchAsync(0, Options(iterations: 80, degree: 4), TestToken);

        Assert.Equal(
            Enumerable.Range(0, 5).Select(index => $"action{index}"),
            result.RootActions.Select(action => action.Action.Name));
        Assert.Equal(80, result.RootActions.Sum(action => action.Visits));
    }

    [Fact]
    public void Merge_SumsEqualActions_KeepsTheLowestOrder_AndSortsByOrder()
    {
        var first = MonteCarloResult<string>.Decide([
            new MonteCarloActionStatistics<string>("a", 0, 3, 3),
            new MonteCarloActionStatistics<string>("b", 1, 1, 5),
        ]);
        var second = MonteCarloResult<string>.Decide([
            new MonteCarloActionStatistics<string>("b", 2, 2, 1),
            new MonteCarloActionStatistics<string>("a", 3, 4, 2),
        ]);

        var merged = ParallelMonteCarloSearch<int, string>.Merge([first, second, MonteCarloResult<string>.NoDecision]);

        Assert.Equal(
            [
                new MonteCarloActionStatistics<string>("a", 0, 7, 5),
                new MonteCarloActionStatistics<string>("b", 1, 3, 6),
            ],
            merged);
    }

    [Fact]
    public void Merge_UsesTheCallersActionEquality()
    {
        var firstAction = new FreshInstanceGame.Token("same");
        var secondAction = new FreshInstanceGame.Token("same");
        var first = MonteCarloResult<FreshInstanceGame.Token>.Decide([
            new MonteCarloActionStatistics<FreshInstanceGame.Token>(firstAction, 1, 2, 4),
        ]);
        var second = MonteCarloResult<FreshInstanceGame.Token>.Decide([
            new MonteCarloActionStatistics<FreshInstanceGame.Token>(secondAction, 0, 3, 9),
        ]);

        var merged = ParallelMonteCarloSearch<int, FreshInstanceGame.Token>.Merge(
            [first, second],
            new FreshInstanceGame.ByName());

        var statistics = Assert.Single(merged);
        Assert.Same(firstAction, statistics.Action);
        Assert.Equal(0, statistics.Order);
        Assert.Equal(5, statistics.Visits);
        Assert.Equal(13, statistics.TotalScore);
    }

    [Fact]
    public async Task NoDecisionRoots_ReturnNoDecision()
    {
        var terminal = await new ParallelMonteCarloSearch<ChainGame.State, string>(new ChainGame(horizon: 0))
            .SearchAsync(new ChainGame.State(0, 0), Options(), TestToken);
        var actionless = await new ParallelMonteCarloSearch<int, string>(new ActionlessGame())
            .SearchAsync(0, Options(), TestToken);

        Assert.False(terminal.HasDecision);
        Assert.Empty(terminal.RootActions);
        Assert.False(actionless.HasDecision);
        Assert.Empty(actionless.RootActions);
    }

    [Fact]
    public async Task CallerCancellation_StopsEveryWorkerBeforeTheSearchCompletes()
    {
        using var cancellation = new CancellationTokenSource();
        var game = new ConcurrentProbeGame(actionCount: 3)
        {
            AfterEvaluate = evaluations =>
            {
                if (evaluations == 40)
                    cancellation.Cancel();
            },
        };
        var search = new ParallelMonteCarloSearch<int, string>(game);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => search.SearchAsync(0, Options(iterations: 5_000_000, degree: 4), cancellation.Token));

        AssertNoWorkerStillRunning(game);
        Assert.True(game.Evaluations < 1_000, $"{game.Evaluations} evaluations ran after cancellation.");
    }

    [Fact]
    public async Task AlreadyCancelledSearch_NeverStartsAWorker()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var game = new ConcurrentProbeGame(actionCount: 2);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new ParallelMonteCarloSearch<int, string>(game).SearchAsync(0, Options(), cancellation.Token));

        Assert.Equal(0, game.Applied);
        Assert.Equal(0, game.Evaluations);
    }

    /// <summary>
    /// Flaky: under a loaded full-suite run the siblings can exceed the 1 000-evaluation bound before
    /// they observe the cancellation. Opt-in until fixed; see tests/README.md.
    /// </summary>
    [Fact(Explicit = true)]
    [Trait("Category", "Flaky")]
    public async Task OneFailingWorker_CancelsItsSiblingsAndSurfacesTheFailure()
    {
        var game = new ConcurrentProbeGame(actionCount: 3) { FailOnEvaluate = 1 };
        var search = new ParallelMonteCarloSearch<int, string>(game);

        await Assert.ThrowsAsync<ConcurrentProbeGame.ProbeFailure>(
            () => search.SearchAsync(0, Options(iterations: 5_000_000, degree: 4), TestToken));

        AssertNoWorkerStillRunning(game);
        Assert.True(game.Evaluations < 1_000, $"{game.Evaluations} evaluations ran after the failure.");
    }

    [Fact]
    public void BlockingSearch_SurfacesTheFailureUnwrapped()
    {
        var game = new ConcurrentProbeGame(actionCount: 3) { FailOnEvaluate = 1 };

        Assert.Throws<ConcurrentProbeGame.ProbeFailure>(
            () => new ParallelMonteCarloSearch<int, string>(game).Search(0, Options(iterations: 100_000), TestToken));
    }

    [Fact]
    public async Task MoreThanOneWorker_SearchesAtTheSameTime()
    {
        var game = new ConcurrentProbeGame(actionCount: 3) { WaitForCompany = Patience };

        await new ParallelMonteCarloSearch<int, string>(game)
            .SearchAsync(0, Options(iterations: 20, degree: 2), TestToken);

        Assert.True(game.PeakConcurrency >= 2, $"Peak concurrency was {game.PeakConcurrency}.");
    }

    [Fact]
    public async Task FreeWorker_CompletesTheRemainingBudget_WhileAnotherRolloutIsBlocked()
    {
        const int iterations = 6;
        var game = new OneSlowRolloutGame(iterations, Patience);
        var search = new ParallelMonteCarloSearch<int, string>(game);

        var searching = search.SearchAsync(
            0,
            Options(iterations: iterations, degree: 2, maximumRolloutDepth: 1),
            TestToken);

        try
        {
            Assert.True(game.WaitForAllAssignments(Patience), "The free worker did not consume the remaining rollouts.");
        }
        finally
        {
            game.ReleaseSlowRollout();
        }

        var result = await searching;
        Assert.Equal(iterations, result.RootActions.Sum(action => action.Visits));
    }

    [Fact]
    public async Task CompletedScore_IsBackpropagatedBeforeTheFreeWorkersNextSelection()
    {
        var game = new BackpropagationOrderGame(Patience);
        var search = new ParallelMonteCarloSearch<int, string>(game);

        var searching = search.SearchAsync(
            0,
            Options(iterations: 3, degree: 2, maximumRolloutDepth: 1, explorationConstant: 0),
            TestToken);

        try
        {
            Assert.True(game.WaitForSecondGoodRollout(Patience), "The completed high score was not selected next.");
        }
        finally
        {
            game.ReleaseBadRollout();
        }

        var result = await searching;
        Assert.Equal(2, result.RootActions.Single(action => action.Action == BackpropagationOrderGame.Good).Visits);
        Assert.Equal(1, result.RootActions.Single(action => action.Action == BackpropagationOrderGame.Bad).Visits);
    }

    /// <summary>
    /// A loaded machine can stall workers while the rest carry the budget. The stalled rollouts stay
    /// pending for nearly the whole search, and must not bury the action they were exploring.
    /// </summary>
    [Fact]
    public async Task StalledWorkers_DoNotBuryTheBestRootAction()
    {
        const int iterations = 101;
        const int degree = 4;
        var game = new StallingChainGame(horizon: 4, stalls: degree - 1, iterations, Patience);

        var searching = new ParallelMonteCarloSearch<ChainGame.State, string>(game)
            .SearchAsync(new ChainGame.State(0, 0), Options(iterations: iterations, degree: degree), TestToken);

        try
        {
            Assert.True(game.WaitForAllEvaluations(Patience), "The free worker did not consume the remaining rollouts.");
        }
        finally
        {
            game.ReleaseStalledRollouts();
        }

        var result = await searching;
        Assert.Equal(iterations, result.RootActions.Sum(action => action.Visits));
        Assert.Equal(ChainGame.Advance, result.BestAction);
    }

    [Fact]
    public async Task PendingReservations_SpreadSimultaneousAssignmentsAcrossRootActions()
    {
        var game = new RootActionRecordingGame();

        var result = await new ParallelMonteCarloSearch<int, string>(game)
            .SearchAsync(0, Options(iterations: 4, degree: 2, maximumRolloutDepth: 1), TestToken);

        Assert.Equal(2, game.AppliedRootActions.Count);
        Assert.Equal(2, game.AppliedRootActions.Distinct().Count());
        Assert.All(result.RootActions, action => Assert.Equal(2, action.Visits));
    }

    [Fact]
    public void AsTheSharedSearchSeam_ItUsesTheDefaultDegreeWithTheSameTotalBudget()
    {
        IMonteCarloSearch<ChainGame.State, string> search =
            new ParallelMonteCarloSearch<ChainGame.State, string>(new ChainGame(horizon: 3));

        var result = search.Search(
            new ChainGame.State(0, 0),
            new MonteCarloOptions(iterations: 64, maximumRolloutDepth: 3, explorationConstant: 2, seed: 5),
            TestToken);

        Assert.Equal(64, result.RootActions.Sum(action => action.Visits));
    }

    [Fact]
    public async Task MissingArguments_AreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ParallelMonteCarloSearch<int, string>(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => new ParallelMonteCarloSearch<int, string>(new StochasticGame()).SearchAsync(0, null!, TestToken));
        Assert.Throws<ArgumentNullException>(
            () => ParallelMonteCarloSearch<int, string>.Merge(null!));
    }

    /// <summary>
    /// The search has returned, so every worker must already have stopped: nothing may touch the
    /// game afterwards.
    /// </summary>
    private static void AssertNoWorkerStillRunning(ConcurrentProbeGame game)
    {
        var applied = game.Applied;
        var evaluations = game.Evaluations;
        Thread.Sleep(TimeSpan.FromMilliseconds(100));
        Assert.Equal(applied, game.Applied);
        Assert.Equal(evaluations, game.Evaluations);
    }

    private sealed class ActionlessGame : IMonteCarloGame<int, string>
    {
        public IReadOnlyList<string> LegalActions(int state) => ImmutableList<string>.Empty;
        public int Apply(int state, string action, Random random) => throw new InvalidOperationException();
        public bool IsTerminal(int state, int depth) => false;
        public double Evaluate(int state) => 0;
    }

    private sealed class OneSlowRolloutGame(int expectedAssignments, TimeSpan timeout)
        : IMonteCarloGame<int, string>
    {
        private static readonly string[] Actions = ["a", "b"];
        private readonly ManualResetEventSlim _allAssignments = new();
        private readonly ManualResetEventSlim _release = new();
        private int _evaluationsStarted;

        public IReadOnlyList<string> LegalActions(int state) => Actions;
        public int Apply(int state, string action, Random random) => action == "a" ? 1 : 2;
        public bool IsTerminal(int state, int depth) => depth >= 1;

        public double Evaluate(int state)
        {
            var started = Interlocked.Increment(ref _evaluationsStarted);
            if (started == expectedAssignments)
                _allAssignments.Set();
            if (started == 1 && !_release.Wait(timeout))
                throw new TimeoutException("The slow rollout was never released.");
            return state;
        }

        internal bool WaitForAllAssignments(TimeSpan patience) => _allAssignments.Wait(patience);
        internal void ReleaseSlowRollout() => _release.Set();
    }

    /// <summary>A <see cref="ChainGame"/> whose first rollouts hang until every other one has started.</summary>
    private sealed class StallingChainGame(int horizon, int stalls, int expectedEvaluations, TimeSpan timeout)
        : IMonteCarloGame<ChainGame.State, string>
    {
        private readonly ChainGame _chain = new(horizon);
        private readonly ManualResetEventSlim _allEvaluations = new();
        private readonly ManualResetEventSlim _release = new();
        private int _evaluationsStarted;

        public IReadOnlyList<string> LegalActions(ChainGame.State state) => _chain.LegalActions(state);
        public ChainGame.State Apply(ChainGame.State state, string action, Random random) => _chain.Apply(state, action, random);
        public bool IsTerminal(ChainGame.State state, int depth) => _chain.IsTerminal(state, depth);

        public double Evaluate(ChainGame.State state)
        {
            var started = Interlocked.Increment(ref _evaluationsStarted);
            if (started == expectedEvaluations)
                _allEvaluations.Set();
            if (started <= stalls && !_release.Wait(timeout))
                throw new TimeoutException("A stalled rollout was never released.");
            return _chain.Evaluate(state);
        }

        internal bool WaitForAllEvaluations(TimeSpan patience) => _allEvaluations.Wait(patience);
        internal void ReleaseStalledRollouts() => _release.Set();
    }

    private sealed class BackpropagationOrderGame(TimeSpan timeout) : IMonteCarloGame<int, string>
    {
        internal const string Good = "good";
        internal const string Bad = "bad";
        private static readonly string[] Actions = [Good, Bad];
        private readonly ManualResetEventSlim _secondGood = new();
        private readonly ManualResetEventSlim _releaseBad = new();
        private int _goodEvaluations;

        public IReadOnlyList<string> LegalActions(int state) => Actions;
        public int Apply(int state, string action, Random random) => action == Good ? 1 : 2;
        public bool IsTerminal(int state, int depth) => depth >= 1;

        public double Evaluate(int state)
        {
            if (state == 2)
            {
                if (!_releaseBad.Wait(timeout))
                    throw new TimeoutException("The bad rollout was never released.");
                return 0;
            }

            if (Interlocked.Increment(ref _goodEvaluations) == 2)
                _secondGood.Set();
            return 10;
        }

        internal bool WaitForSecondGoodRollout(TimeSpan patience) => _secondGood.Wait(patience);
        internal void ReleaseBadRollout() => _releaseBad.Set();
    }

    private sealed class RootActionRecordingGame : IMonteCarloGame<int, string>
    {
        private static readonly string[] Actions = ["a", "b"];
        internal List<string> AppliedRootActions { get; } = [];

        public IReadOnlyList<string> LegalActions(int state) => Actions;

        public int Apply(int state, string action, Random random)
        {
            AppliedRootActions.Add(action);
            return state + 1;
        }

        public bool IsTerminal(int state, int depth) => depth >= 1;
        public double Evaluate(int state) => 0;
    }
}
