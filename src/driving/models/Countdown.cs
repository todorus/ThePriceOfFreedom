namespace InteractiveFiction.Driving.Models;

/// <summary>
/// The time a drive has taken, against its <paramref name="Limit"/>, if it has one. The physics step owns it: each step
/// moves it on with <see cref="Tick"/>, until the bike arrives and it is <see cref="Stop"/>ped. What the screen shows
/// between two steps is <see cref="Shown"/>, so a countdown moves on every frame without running ahead of the clock.
/// </summary>
/// <param name="Limit">How long the drive may take; none for a drive without a deadline.</param>
public sealed record Countdown(TimeSpan? Limit)
{
    /// <summary>
    /// How long the drive has taken so far, in seconds. Kept as seconds rather than a <see cref="TimeSpan"/>, which
    /// would round every physics step down to its 100 ns ticks and fall behind over a long drive.
    /// </summary>
    public double ElapsedSeconds { get; init; }

    /// <summary>How long the drive has taken so far.</summary>
    public TimeSpan Elapsed => Span(ElapsedSeconds);

    /// <summary>Whether the clock has stopped, because the bike arrived.</summary>
    public bool Stopped { get; init; }

    /// <summary>The time left before the limit, never below 0; none without a limit.</summary>
    public TimeSpan? Remaining => Limit is { } limit ? Span(Math.Max(limit.TotalSeconds - ElapsedSeconds, 0)) : null;

    /// <summary>Whether the time has run out: the drive has taken all of its limit. Never without a limit.</summary>
    public bool Expired => Limit is { } limit && ElapsedSeconds >= limit.TotalSeconds;

    /// <summary>Whether the drive is within its deadline: it has a time left, or no limit at all.</summary>
    public bool DeadlineMet => !Expired;

    /// <summary>
    /// The clock, <paramref name="seconds"/> later: one physics step. A step that is negative or not a number moves it
    /// nowhere, and so does any step once it has stopped.
    /// </summary>
    public Countdown Tick(double seconds)
    {
        if (Stopped || !double.IsFinite(seconds) || seconds <= 0)
            return this;

        var elapsed = ElapsedSeconds + seconds;
        return this with { ElapsedSeconds = double.IsFinite(elapsed) ? elapsed : double.MaxValue };
    }

    /// <summary>The clock, stopped where it is: it takes no more time.</summary>
    public Countdown Stop() => Stopped ? this : this with { Stopped = true };

    /// <summary>
    /// The time left to show on a frame between two physics steps: <see cref="Remaining"/> as of the last step, less
    /// the part of the step under way that has passed. It never goes below 0 nor above <see cref="Remaining"/>, so it
    /// never shows more time than the clock holds. Once stopped, it shows <see cref="Remaining"/>. None without a limit.
    /// </summary>
    /// <param name="fraction">How much of the physics step under way has passed, from 0 to 1.</param>
    /// <param name="step">How long a physics step is, in seconds: the last one taken.</param>
    public TimeSpan? Shown(double fraction, double step)
    {
        if (Remaining is not { } remaining)
            return null;
        if (Stopped || !double.IsFinite(fraction) || !double.IsFinite(step) || fraction <= 0 || step <= 0)
            return remaining;

        var left = Limit!.Value.TotalSeconds - ElapsedSeconds - Math.Min(fraction, 1) * step;
        return Span(Math.Max(left, 0));
    }

    /// <summary>Seconds as a <see cref="TimeSpan"/>, to the nearest tick, and no further than it can hold.</summary>
    private static TimeSpan Span(double seconds)
    {
        var ticks = Math.Round(seconds * TimeSpan.TicksPerSecond);
        return ticks >= long.MaxValue ? TimeSpan.MaxValue : TimeSpan.FromTicks((long)ticks);
    }
}
