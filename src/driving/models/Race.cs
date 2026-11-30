namespace InteractiveFiction.Driving.Models;

/// <summary>Where a drive is in its race against the clock.</summary>
public enum RaceState
{
    /// <summary>The bike is on its way, and the drive can still succeed or fail.</summary>
    Driving,

    /// <summary>The time ran out before the bike arrived. The drive is over and does not finish any more.</summary>
    Failed,

    /// <summary>The bike crossed the finish in time, or on a drive without a limit. The drive is over.</summary>
    Completed,
}

/// <summary>
/// A drive's race against its <see cref="Clock"/>: a one-way state machine from <see cref="RaceState.Driving"/> to
/// either <see cref="RaceState.Failed"/>, once the time runs out, or <see cref="RaceState.Completed"/>, once the bike
/// arrives. Whichever comes first decides it: once the race has left <see cref="RaceState.Driving"/>, neither the clock
/// nor the bike changes it any more, and the clock is stopped.
/// </summary>
/// <param name="Clock">The time the drive has taken, against its limit, if it has one.</param>
public sealed record Race(Countdown Clock)
{
    /// <summary>Where the race is.</summary>
    public RaceState State { get; init; } = RaceState.Driving;

    /// <summary>Whether the race is still on: neither failed nor completed.</summary>
    public bool Driving => State == RaceState.Driving;

    /// <summary>
    /// The race, <paramref name="seconds"/> later: one physics step. Once the clock has taken all of its limit, the race
    /// is <see cref="RaceState.Failed"/>, and reaching the limit exactly is too late. Without a limit it never fails.
    /// Once the race is over, a step changes nothing.
    /// </summary>
    public Race Tick(double seconds)
    {
        if (!Driving)
            return this;

        var clock = Clock.Tick(seconds);
        return clock.Expired
            ? this with { Clock = clock.Stop(), State = RaceState.Failed }
            : this with { Clock = clock };
    }

    /// <summary>
    /// The race, the bike having arrived: <see cref="RaceState.Completed"/>, with the clock stopped where it is. Once the
    /// race is over, arriving changes nothing, so a bike that rolls over the finish after the time ran out has failed.
    /// </summary>
    public Race Arrive() => Driving ? this with { Clock = Clock.Stop(), State = RaceState.Completed } : this;
}
