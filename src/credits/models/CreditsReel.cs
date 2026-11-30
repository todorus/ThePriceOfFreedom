using System.Collections.Immutable;

namespace InteractiveFiction.Credits.Models;

/// <summary>How long the credits' title holds, the pages move, and a credit without pairs holds, in seconds.</summary>
/// <param name="TitleHold">How long the title holds, centred, before the first credit moves in.</param>
/// <param name="Transition">How long the move from one page to the next takes.</param>
/// <param name="CreditHold">How long a credit without pairs holds.</param>
/// <remarks>Negative or undefined values count as 0.</remarks>
public sealed record ReelTiming(float TitleHold, float Transition, float CreditHold)
{
    /// <summary>The timing with every negative or undefined value as 0.</summary>
    public ReelTiming Clamped() => new(Seconds.Clamp(TitleHold), Seconds.Clamp(Transition), Seconds.Clamp(CreditHold));
}

/// <summary>
/// One of a credit's pairs, as far as its timing goes: whether it has a sound to wait for, the least time it shows, and
/// the pause after it. It shows for the longer of its sound and <paramref name="Minimum"/>, so a minimum shorter than
/// the sound never cuts the sound short.
/// </summary>
/// <param name="HasSound">Whether the pair has a sound, which it waits for.</param>
/// <param name="Minimum">The least time the pair shows, in seconds.</param>
/// <param name="Delay">The pause after the pair, before the next pair or the next credit, in seconds.</param>
/// <remarks>Negative or undefined times count as 0.</remarks>
public sealed record ReelPair(bool HasSound, float Minimum, float Delay)
{
    /// <summary>The pair with every negative or undefined time as 0.</summary>
    public ReelPair Clamped() => new(HasSound, Seconds.Clamp(Minimum), Seconds.Clamp(Delay));
}

/// <summary>Where the credits' pages are.</summary>
public enum ReelPhase
{
    /// <summary>The title, or a credit without pairs, holds.</summary>
    Holding,

    /// <summary>A pair shows: for its minimum, and until its sound has been heard.</summary>
    Showing,

    /// <summary>The pause after a pair.</summary>
    Pausing,

    /// <summary>The move to the next page.</summary>
    Moving,

    /// <summary>The last page has held: the credits are over.</summary>
    Over,
}

/// <summary>What happened on a step of a <see cref="CreditsReel"/>.</summary>
public enum ReelCueKind
{
    /// <summary>Nothing to tell.</summary>
    None,

    /// <summary>A credit's page has moved into place, and its first pair, if any, starts.</summary>
    Arrived,

    /// <summary>The next pair of the credit on show starts.</summary>
    Pair,

    /// <summary>The last page has held: the credits are over.</summary>
    Over,
}

/// <summary>What happened on a step of a <see cref="CreditsReel"/>, and for which credit and pair.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Credit">The credit, counting from 0; -1 for <see cref="ReelCueKind.None"/> and <see cref="ReelCueKind.Over"/>.</param>
/// <param name="Pair">The pair that starts, counting from 0; -1 when none does.</param>
public readonly record struct ReelCue(ReelCueKind Kind, int Credit = -1, int Pair = -1)
{
    public static ReelCue None => new(ReelCueKind.None);
}

/// <summary>
/// The credits as pages, one screen each: the title first, then a page per credit. The title holds for
/// <see cref="ReelTiming.TitleHold"/>, then each page moves to the next in <see cref="ReelTiming.Transition"/>, easing in
/// and out. On a credit's page its pairs play in turn: each shows for its own minimum, and until its sound has been heard
/// (<see cref="OnHeard"/>), then pauses for its delay before the next pair starts. After the last pair's delay, the page
/// moves on. A credit without pairs holds for <see cref="ReelTiming.CreditHold"/>. Once the last page is done, the
/// credits are over.
/// </summary>
/// <remarks>
/// <see cref="Advance"/> moves time on, and crosses at most one boundary between phases per call, carrying the time left
/// over into the next phase. A pair that waited for its sound ends from the step that finds it heard.
/// </remarks>
/// <param name="Credits">Each credit's pairs, in order.</param>
/// <param name="Timing">How long the title and the credits without pairs hold, and the pages move.</param>
/// <param name="Page">The page on show, or moved away from: 0 is the title, 1 the first credit.</param>
/// <param name="PairIndex">The pair showing or pausing on the page, counting from 0; -1 when none.</param>
/// <param name="Phase">Where the page is.</param>
/// <param name="Elapsed">How long the phase has lasted, in seconds.</param>
/// <param name="Heard">Whether the pair showing has been heard.</param>
public sealed record CreditsReel(
    ImmutableList<ImmutableList<ReelPair>> Credits,
    ReelTiming Timing,
    int Page,
    int PairIndex,
    ReelPhase Phase,
    float Elapsed,
    bool Heard)
{
    /// <summary>The credits before they move: the title holds.</summary>
    /// <param name="credits">Each credit's pairs, in order.</param>
    /// <param name="timing">How long the title and the credits without pairs hold, and the pages move.</param>
    public static CreditsReel Start(IEnumerable<IEnumerable<ReelPair>> credits, ReelTiming timing)
    {
        ArgumentNullException.ThrowIfNull(credits);
        ArgumentNullException.ThrowIfNull(timing);
        var pairs = credits
            .Select(credit => (credit ?? []).Where(pair => pair is not null).Select(pair => pair.Clamped()).ToImmutableList())
            .ToImmutableList();
        return new CreditsReel(pairs, timing.Clamped(), 0, -1, ReelPhase.Holding, 0f, true);
    }

    /// <summary>How many pages the credits have moved on, easing in and out between two pages: 0 is the title.</summary>
    public float Position => Phase == ReelPhase.Moving ? Page + Ease(Progress) : Page;

    /// <summary>The credit on show, counting from 0; -1 on the title.</summary>
    public int Credit => Page - 1;

    /// <summary>Moves time on by <paramref name="delta"/> seconds.</summary>
    /// <returns>The credits afterwards, and what happened.</returns>
    public (CreditsReel Next, ReelCue Cue) Advance(float delta)
    {
        if (Phase == ReelPhase.Over)
            return (this, ReelCue.None);

        var step = float.IsNaN(delta) ? 0f : MathF.Max(0f, delta);
        var elapsed = Elapsed + step;
        switch (Phase)
        {
            case ReelPhase.Holding:
            {
                var hold = Page == 0 ? Timing.TitleHold : Timing.CreditHold;
                return elapsed < hold ? (this with { Elapsed = elapsed }, ReelCue.None) : Leave(Leftover(elapsed, hold, step));
            }
            case ReelPhase.Showing:
            {
                var pair = CurrentPair;
                if (elapsed < pair.Minimum || (pair.HasSound && !Heard))
                    return (this with { Elapsed = elapsed }, ReelCue.None);
                return (this with { Phase = ReelPhase.Pausing, Elapsed = Leftover(elapsed, pair.Minimum, step) }, ReelCue.None);
            }
            case ReelPhase.Pausing:
            {
                var pair = CurrentPair;
                if (elapsed < pair.Delay)
                    return (this with { Elapsed = elapsed }, ReelCue.None);
                var leftover = Leftover(elapsed, pair.Delay, step);
                if (PairIndex + 1 >= Credits[Credit].Count)
                    return Leave(leftover);
                var next = this with { PairIndex = PairIndex + 1, Phase = ReelPhase.Showing, Elapsed = leftover, Heard = false };
                return (next, new ReelCue(ReelCueKind.Pair, Credit, next.PairIndex));
            }
            default:
            {
                if (elapsed < Timing.Transition)
                    return (this with { Elapsed = elapsed }, ReelCue.None);
                var leftover = Leftover(elapsed, Timing.Transition, step);
                var page = Page + 1;
                var pairs = Credits[page - 1];
                var arrived = this with
                {
                    Page = page,
                    PairIndex = pairs.Count > 0 ? 0 : -1,
                    Phase = pairs.Count > 0 ? ReelPhase.Showing : ReelPhase.Holding,
                    Elapsed = leftover,
                    Heard = false,
                };
                return (arrived, new ReelCue(ReelCueKind.Arrived, arrived.Credit, arrived.PairIndex));
            }
        }
    }

    /// <summary>
    /// The sound of <paramref name="pair"/> of <paramref name="credit"/> (both counting from 0) has been heard. It counts
    /// only while that pair shows, so a late answer, for a pair or a credit no longer on show, changes nothing.
    /// </summary>
    public CreditsReel OnHeard(int credit, int pair) =>
        Phase == ReelPhase.Showing && credit == Credit && pair == PairIndex && !Heard ? this with { Heard = true } : this;

    private ReelPair CurrentPair => Credits[Credit][PairIndex];

    /// <summary>The page is done: move to the next, or end the credits after the last.</summary>
    private (CreditsReel, ReelCue) Leave(float leftover) =>
        Page >= Credits.Count
            ? (this with { Phase = ReelPhase.Over, Elapsed = 0f }, new ReelCue(ReelCueKind.Over))
            : (this with { Phase = ReelPhase.Moving, Elapsed = leftover }, ReelCue.None);

    /// <summary>
    /// The time past the end of a phase that this step carries into the next one: never more than the step, so a phase
    /// that waited for a sound starts the next one from now.
    /// </summary>
    private static float Leftover(float elapsed, float end, float step) => MathF.Min(elapsed - end, step);

    private float Progress => Timing.Transition <= 0f ? 1f : Math.Clamp(Elapsed / Timing.Transition, 0f, 1f);

    /// <summary>Eases in and out: slow at both ends, quickest half-way.</summary>
    private static float Ease(float t) => (1f - MathF.Cos(MathF.PI * t)) / 2f;
}

/// <summary>Times in seconds, as the credits take them.</summary>
internal static class Seconds
{
    /// <summary>The time, with a negative or undefined one as 0.</summary>
    public static float Clamp(float seconds) => float.IsNaN(seconds) ? 0f : MathF.Max(0f, seconds);
}
