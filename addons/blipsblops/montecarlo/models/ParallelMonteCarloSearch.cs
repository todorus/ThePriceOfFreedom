using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>
/// A rollout-parallel Monte Carlo search whose coordinator exclusively owns one shared tree.
/// Persistent workers simulate one assigned snapshot at a time and return only its score.
/// </summary>
/// <remarks>
/// <para>
/// The coordinator serializes selection, expansion, pending-path reservation, and backpropagation.
/// A completed score is incorporated before that newly free worker receives its next assignment.
/// Pending visits participate in UCT visit counts, spreading simultaneous work without assigning an
/// evaluator-scale virtual loss: until it reports, a pending visit is scored at its parent's estimate.
/// A loaded machine can stall a worker for most of a search, and its reservation must neither bury
/// nor flatter the action it is exploring.
/// </para>
/// <para>
/// The game may be called by rollout workers concurrently. Its purity contract makes that safe. A
/// worker has its own seeded <see cref="Random"/>; the coordinator briefly uses that same instance
/// for its expansion before returning it to the worker. Completion ordering can change later UCT
/// choices when several workers run, so multi-worker searches are intentionally nondeterministic.
/// </para>
/// </remarks>
public sealed class ParallelMonteCarloSearch<TState, TAction> : IMonteCarloSearch<TState, TAction>
    where TAction : notnull
{
    private readonly IMonteCarloGame<TState, TAction> _game;

    /// <param name="game">The problem whose immutable states workers simulate.</param>
    /// <param name="actionComparer">
    /// Retained for source compatibility with root-parallel searches. A shared-tree search asks for
    /// the root actions once and associates them by stable legal-action index, so it does not need
    /// cross-worker action equality. The standalone <see cref="Merge"/> utility accepts its comparer
    /// directly.
    /// </param>
    public ParallelMonteCarloSearch(
        IMonteCarloGame<TState, TAction> game,
        IEqualityComparer<TAction>? actionComparer = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
        _ = actionComparer;
    }

    /// <summary>
    /// Searches with <see cref="ParallelMonteCarloOptions.DefaultDegreeOfParallelism"/> rollout
    /// workers sharing <paramref name="options"/>' total budget and one tree.
    /// </summary>
    public MonteCarloResult<TAction> Search(
        TState root,
        MonteCarloOptions options,
        CancellationToken cancellationToken = default) =>
        Search(root, new ParallelMonteCarloOptions(options), cancellationToken);

    /// <summary>Searches as <see cref="SearchAsync"/> does, blocking until every worker has stopped.</summary>
    public MonteCarloResult<TAction> Search(
        TState root,
        ParallelMonteCarloOptions options,
        CancellationToken cancellationToken = default) =>
        SearchAsync(root, options, cancellationToken).GetAwaiter().GetResult();

    /// <summary>
    /// Continuously assigns single rollouts to available workers until exactly the total iteration
    /// budget has been dispatched, then waits for every outstanding result.
    /// </summary>
    /// <remarks>
    /// The returned task completes only once every worker has stopped, whatever the outcome, so no
    /// work is left running behind a result, failure, or cancellation. A failure cancels the other
    /// workers and is rethrown unchanged; caller cancellation surfaces as an
    /// <see cref="OperationCanceledException"/>. Neither outcome returns partial statistics.
    /// </remarks>
    public async Task<MonteCarloResult<TAction>> SearchAsync(
        TState root,
        ParallelMonteCarloOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        var tree = new MonteCarloSearchTree<TState, TAction>(_game, root, options.Search);
        if (!tree.HasDecision)
            return MonteCarloResult<TAction>.NoDecision;

        using var workersCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var completions = Channel.CreateUnbounded<WorkerCompletion>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });
        var workers = CreateWorkers(options, tree, completions.Writer, workersCancellation);

        ExceptionDispatchInfo? coordinatorFailure = null;
        ExceptionDispatchInfo? workerFailure = null;
        var workerFailureIndex = int.MaxValue;
        var dispatched = 0;
        var outstanding = 0;

        try
        {
            foreach (var worker in workers)
            {
                Dispatch(worker, tree);
                dispatched++;
                outstanding++;
            }

            while (outstanding > 0)
            {
                var completion = await completions.Reader.ReadAsync().ConfigureAwait(false);
                outstanding--;
                var worker = workers[completion.WorkerIndex];
                var reservation = worker.Reservation ??
                    throw new InvalidOperationException("A Monte Carlo worker completed without an assignment.");
                worker.Reservation = null;

                if (completion.Failure is null)
                    MonteCarloSearchTree<TState, TAction>.Complete(reservation, completion.Score);
                else
                {
                    MonteCarloSearchTree<TState, TAction>.Abandon(reservation);
                    if (completion.Failure is not OperationCanceledException &&
                        completion.WorkerIndex < workerFailureIndex)
                    {
                        workerFailure = ExceptionDispatchInfo.Capture(completion.Failure);
                        workerFailureIndex = completion.WorkerIndex;
                    }
                }

                if (!workersCancellation.IsCancellationRequested && dispatched < options.Search.Iterations)
                {
                    Dispatch(worker, tree);
                    dispatched++;
                    outstanding++;
                }
                else
                    worker.Assignments.Writer.TryComplete();
            }
        }
        catch (Exception exception)
        {
            coordinatorFailure = ExceptionDispatchInfo.Capture(exception);
            workersCancellation.Cancel();
        }
        finally
        {
            if (workerFailure is not null || cancellationToken.IsCancellationRequested || coordinatorFailure is not null)
                workersCancellation.Cancel();
            foreach (var worker in workers)
                worker.Assignments.Writer.TryComplete();

            try
            {
                await Task.WhenAll(workers.Select(worker => worker.Task)).ConfigureAwait(false);
            }
            catch
            {
                // Worker failures are transported through the completion channel and handled below.
            }
        }

        workerFailure?.Throw();
        cancellationToken.ThrowIfCancellationRequested();
        coordinatorFailure?.Throw();
        return tree.Result();
    }

    /// <summary>
    /// Combines root statistics from independent results. Retained as a standalone compatibility
    /// utility even though a shared-tree search backpropagates individual rollout scores instead.
    /// Equal actions have their visits and scores added and keep their lowest legal-action index.
    /// </summary>
    public static ImmutableList<MonteCarloActionStatistics<TAction>> Merge(
        IEnumerable<MonteCarloResult<TAction>> results,
        IEqualityComparer<TAction>? actionComparer = null)
    {
        ArgumentNullException.ThrowIfNull(results);
        actionComparer ??= EqualityComparer<TAction>.Default;

        var merged = new List<MonteCarloActionStatistics<TAction>>();
        var indexByAction = new Dictionary<TAction, int>(actionComparer);
        foreach (var result in results)
        {
            ArgumentNullException.ThrowIfNull(result, nameof(results));
            foreach (var statistics in result.RootActions)
            {
                if (!indexByAction.TryGetValue(statistics.Action, out var index))
                {
                    indexByAction.Add(statistics.Action, merged.Count);
                    merged.Add(statistics);
                    continue;
                }

                var existing = merged[index];
                merged[index] = existing with
                {
                    Order = Math.Min(existing.Order, statistics.Order),
                    Visits = existing.Visits + statistics.Visits,
                    TotalScore = existing.TotalScore + statistics.TotalScore,
                };
            }
        }

        return merged.OrderBy(statistics => statistics.Order).ToImmutableList();
    }

    private static Worker[] CreateWorkers(
        ParallelMonteCarloOptions options,
        MonteCarloSearchTree<TState, TAction> tree,
        ChannelWriter<WorkerCompletion> completions,
        CancellationTokenSource cancellation)
    {
        var workers = new Worker[options.WorkerCount];
        for (var index = 0; index < workers.Length; index++)
        {
            var assignments = Channel.CreateUnbounded<MonteCarloSearchTree<TState, TAction>.RolloutAssignment>(
                new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
            var worker = new Worker(index, new Random(ParallelMonteCarloOptions.WorkerSeed(options.Search.Seed, index)), assignments);
            worker.Task = Task.Run(() => RunWorker(worker, tree, completions, cancellation));
            workers[index] = worker;
        }

        return workers;
    }

    private static async Task RunWorker(
        Worker worker,
        MonteCarloSearchTree<TState, TAction> tree,
        ChannelWriter<WorkerCompletion> completions,
        CancellationTokenSource cancellation)
    {
        await foreach (var assignment in worker.Assignments.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                var score = tree.RollOut(assignment, worker.Random, cancellation.Token);
                await completions.WriteAsync(new WorkerCompletion(worker.Index, score, null)).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                await completions.WriteAsync(new WorkerCompletion(worker.Index, 0, exception)).ConfigureAwait(false);
                if (exception is not OperationCanceledException)
                    cancellation.Cancel();
                return;
            }
        }
    }

    private static void Dispatch(Worker worker, MonteCarloSearchTree<TState, TAction> tree)
    {
        var reservation = tree.Assign(worker.Random);
        worker.Reservation = reservation;
        if (!worker.Assignments.Writer.TryWrite(reservation.Rollout))
            throw new InvalidOperationException("A Monte Carlo worker stopped before accepting its assignment.");
    }

    private sealed class Worker(
        int index,
        Random random,
        Channel<MonteCarloSearchTree<TState, TAction>.RolloutAssignment> assignments)
    {
        internal int Index { get; } = index;
        internal Random Random { get; } = random;
        internal Channel<MonteCarloSearchTree<TState, TAction>.RolloutAssignment> Assignments { get; } = assignments;
        internal MonteCarloSearchTree<TState, TAction>.Reservation? Reservation { get; set; }
        internal Task Task { get; set; } = Task.CompletedTask;
    }

    private sealed record WorkerCompletion(int WorkerIndex, double Score, Exception? Failure);
}
