using System.Threading;

namespace BlipsAndBlops.MonteCarlo;

/// <summary>
/// Plans from one state and reports what it found. The seam every search implementation shares, so a
/// caller can swap a single tree for a parallel one — or for a stub in its own tests — without
/// knowing how the plan was produced.
/// </summary>
public interface IMonteCarloSearch<TState, TAction>
{
    /// <summary>
    /// Searches <paramref name="root"/> within the supplied budget. Cancellation surfaces as an
    /// <see cref="System.OperationCanceledException"/> rather than a partial result: a plan built
    /// from an abandoned budget is not a plan the caller asked for.
    /// </summary>
    MonteCarloResult<TAction> Search(
        TState root,
        MonteCarloOptions options,
        CancellationToken cancellationToken = default);
}
