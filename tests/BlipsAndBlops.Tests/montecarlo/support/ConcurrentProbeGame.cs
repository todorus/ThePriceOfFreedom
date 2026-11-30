using BlipsAndBlops.MonteCarlo;

namespace BlipsAndBlops.Tests.montecarlo.support;

/// <summary>
/// A never-ending game that is safe to share between workers and watches how they use it: how many
/// transitions and evaluations happened, and how many workers were evaluating at the same moment.
/// </summary>
internal sealed class ConcurrentProbeGame(int actionCount) : IMonteCarloGame<int, string>
{
    private readonly string[] _actions =
        Enumerable.Range(0, actionCount).Select(index => $"action{index}").ToArray();

    private readonly ManualResetEventSlim _companyArrived = new();
    private int _applied;
    private int _evaluations;
    private int _evaluating;
    private int _peakEvaluating;

    internal int Applied => Volatile.Read(ref _applied);
    internal int Evaluations => Volatile.Read(ref _evaluations);

    /// <summary>The most evaluations that were ever in progress at once.</summary>
    internal int PeakConcurrency => Volatile.Read(ref _peakEvaluating);

    /// <summary>Runs after each evaluation, with the number of evaluations so far across all workers.</summary>
    internal Action<int>? AfterEvaluate { get; init; }

    /// <summary>When set, the transition with this number, counted across all workers, throws.</summary>
    internal int? FailOnApply { get; init; }

    /// <summary>When set, the evaluation with this number, counted across all workers, throws.</summary>
    internal int? FailOnEvaluate { get; init; }

    /// <summary>
    /// When set, an evaluation that finds itself alone waits up to this long for a second one to
    /// start, so a test can prove two workers really overlap instead of hoping the scheduler shows it.
    /// </summary>
    internal TimeSpan? WaitForCompany { get; init; }

    public IReadOnlyList<string> LegalActions(int state) => _actions;

    public int Apply(int state, string action, Random random)
    {
        if (Interlocked.Increment(ref _applied) == FailOnApply)
            throw new ProbeFailure();
        return state + 1;
    }

    public bool IsTerminal(int state, int depth) => false;

    public double Evaluate(int state)
    {
        var evaluating = Interlocked.Increment(ref _evaluating);
        try
        {
            RecordPeak(evaluating);
            if (WaitForCompany is { } timeout)
            {
                if (evaluating >= 2)
                    _companyArrived.Set();
                else
                    _companyArrived.Wait(timeout);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _evaluating);
        }

        var evaluations = Interlocked.Increment(ref _evaluations);
        if (evaluations == FailOnEvaluate)
            throw new ProbeFailure();
        AfterEvaluate?.Invoke(evaluations);
        return state % 3;
    }

    private void RecordPeak(int evaluating)
    {
        var peak = Volatile.Read(ref _peakEvaluating);
        while (evaluating > peak)
        {
            var seen = Interlocked.CompareExchange(ref _peakEvaluating, evaluating, peak);
            if (seen == peak)
                return;
            peak = seen;
        }
    }

    internal sealed class ProbeFailure() : Exception("The probe game failed on purpose.");
}
