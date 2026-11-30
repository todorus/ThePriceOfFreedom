namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How a drive ends: how far the road runs on past the target, so the highway looks endless, and how the arrival plays
/// out once the bike reaches it. Lengths are in metres, times in real seconds.
/// </summary>
public sealed record ArrivalSettings
{
    /// <summary>
    /// How far the highway goes on past the target. Long enough that the end wall never shows: further than the bike
    /// rolls while the simulation slows down at top speed, plus as far as the camera sees ahead of it.
    /// </summary>
    public float RunOut { get; init; } = 500f;

    /// <summary>How long the simulation takes to slow from full speed to a standstill once the bike arrives.</summary>
    public float SlowDownTime { get; init; } = 2f;

    /// <summary>How long the paused picture holds before it fades.</summary>
    public float HoldTime { get; init; } = 0.3f;

    /// <summary>How long the fade to black takes.</summary>
    public float FadeTime { get; init; } = 0.5f;

    /// <summary>These settings with every value in a range an arrival can play out with.</summary>
    public ArrivalSettings Sanitized() => this with
    {
        RunOut = MathF.Max(RunOut, 0),
        SlowDownTime = MathF.Max(SlowDownTime, 0),
        HoldTime = MathF.Max(HoldTime, 0),
        FadeTime = MathF.Max(FadeTime, 0),
    };
}

/// <summary>A moment of an arrival.</summary>
/// <param name="TimeScale">How fast the simulation runs, from 1 (as normal) to 0 (paused).</param>
/// <param name="Fade">How far the screen has faded to black, from 0 (not at all) to 1 (black).</param>
/// <param name="Finished">Whether the screen is black and the next scene can come.</param>
public readonly record struct ArrivalFrame(float TimeScale, float Fade, bool Finished);

/// <summary>
/// How an arrival plays out over real time: the simulation slows down evenly until it is paused, the paused picture
/// holds, and then the screen fades evenly to black. A phase that takes no time is a step. A failed drive plays the
/// slow-down only (<see cref="SlowDown"/>).
/// </summary>
public static class ArrivalSequence
{
    /// <summary>The arrival <paramref name="elapsed"/> real seconds after the bike reached the target.</summary>
    public static ArrivalFrame At(float elapsed, ArrivalSettings settings)
    {
        var s = settings.Sanitized();
        var t = MathF.Max(elapsed, 0);

        var timeScale = 1 - Progress(t, s.SlowDownTime);
        var fade = Progress(t - s.SlowDownTime - s.HoldTime, s.FadeTime);
        var finished = t >= s.SlowDownTime + s.HoldTime + s.FadeTime;
        return new ArrivalFrame(timeScale, fade, finished);
    }

    /// <summary>
    /// The slow-down alone, <paramref name="elapsed"/> real seconds after the drive failed: the simulation slows down
    /// as on an arrival and then stays paused. The screen never fades, and the sequence never finishes, since a failed
    /// drive waits for the player to restart or leave it.
    /// </summary>
    public static ArrivalFrame SlowDown(float elapsed, ArrivalSettings settings) =>
        At(elapsed, settings) with { Fade = 0, Finished = false };

    private static float Progress(float t, float duration) =>
        t < 0 ? 0 : duration <= 0 ? 1 : Math.Clamp(t / duration, 0, 1);
}
