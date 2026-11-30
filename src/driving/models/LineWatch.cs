namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How long the bike has been riding the line between two lanes, where neither lane's cars reach it, and when that
/// has gone on long enough for the traffic to set a trap. Each stretch on a line (an episode) waits its own delay,
/// between <see cref="TrafficSettings.TrapDelayMin"/> and <see cref="TrafficSettings.TrapDelayMax"/>, hashed from the
/// seed and the episode.
/// </summary>
/// <param name="Line">The line the bike is riding, or <c>null</c>. Line <c>i</c> lies between lanes <c>i</c> and <c>i + 1</c>.</param>
/// <param name="Riding">How long the bike has been on <paramref name="Line"/>, in seconds, since it got there or the last trap.</param>
/// <param name="Delay">How long it may ride the line before a trap is set, in seconds.</param>
/// <param name="Episode">Counts the stretches on a line, so every one waits its own delay.</param>
public sealed record LineWatch(int? Line, double Riding, double Delay, int Episode)
{
    private const ulong DelaySalt = 4;

    /// <summary>Nobody on a line, before the journey starts.</summary>
    public static readonly LineWatch None = new(null, 0, 0, 0);

    /// <summary>Whether the bike has ridden its line long enough for a trap.</summary>
    public bool IsArmed => Line is not null && Riding >= Delay;

    /// <summary>How far to the side of the spine <paramref name="line"/> lies; positive is screen up.</summary>
    public static float OffsetOf(HighwayLayout layout, int line) => (layout.LaneOffset(line) + layout.LaneOffset(line + 1)) / 2;

    /// <summary>
    /// The line between two lanes within <paramref name="margin"/> of <paramref name="offset"/>, or <c>null</c>. The
    /// road's outer edges are not lines.
    /// </summary>
    public static int? LineAt(HighwayLayout layout, float offset, float margin)
    {
        for (var line = 0; line < layout.LaneCount - 1; line++)
        {
            if (MathF.Abs(offset - OffsetOf(layout, line)) <= margin)
                return line;
        }

        return null;
    }

    /// <summary>
    /// The watch <paramref name="delta"/> seconds on, with the bike now on <paramref name="line"/>: the timer runs on
    /// while it stays on the same line, and starts over, with a new delay, whenever it leaves it or moves to another.
    /// </summary>
    public static LineWatch Step(LineWatch watch, int? line, TrafficSettings settings, double delta)
    {
        var dt = Math.Max(delta, 0);
        if (line is null)
            return watch.Line is null ? watch : watch with { Line = null, Riding = 0 };
        if (line == watch.Line)
            return watch with { Riding = watch.Riding + dt };
        return Begin(watch.Episode + 1, line, settings);
    }

    /// <summary>The watch once a trap is set: the bike stays on its line, and waits a new delay for the next one.</summary>
    public LineWatch Sprung(TrafficSettings settings) => Begin(Episode + 1, Line, settings);

    private static LineWatch Begin(int episode, int? line, TrafficSettings settings)
    {
        var s = settings.Sanitized();
        var delay = s.TrapDelayMin + TrafficPattern.Unit(s.Seed, 0, episode, DelaySalt) * (s.TrapDelayMax - s.TrapDelayMin);
        return new LineWatch(line, 0, delay, episode);
    }
}
