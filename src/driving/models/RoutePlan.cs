using System.Collections.Immutable;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// One of the two forks of a split. The four lanes divide in two: the two nearest the camera (lanes 0 and 1) go one
/// way, the two furthest (lanes 2 and 3) the other.
/// </summary>
public enum ForkSide
{
    /// <summary>The fork of the lanes nearest the camera, which bends towards screen down.</summary>
    Near = 0,

    /// <summary>The fork of the lanes furthest from the camera, which bends towards screen up.</summary>
    Far = 1,
}

public static class ForkSideExtensions
{
    /// <summary>The other fork.</summary>
    public static ForkSide Other(this ForkSide side) => side == ForkSide.Near ? ForkSide.Far : ForkSide.Near;

    /// <summary>−1 for the near fork (screen down), +1 for the far fork (screen up).</summary>
    public static int Sign(this ForkSide side) => side == ForkSide.Near ? -1 : 1;
}

/// <summary>A split on the main route.</summary>
/// <param name="MainDistance">
/// How far along the main route's full-width road, from where the bike starts, the road splits; the junctions before it
/// do not count.
/// </param>
/// <param name="Correct">The fork that stays on the main route; the other one is a detour.</param>
public readonly record struct PlannedSplit(float MainDistance, ForkSide Correct);

/// <summary>
/// The route a drive follows, without its road: how long the main route is, where it splits and which fork stays on
/// it, and how much a wrong fork adds. It is all the road's generator needs to know, so it can come from anywhere: the
/// drive's distance and number of forks (<see cref="RoutePlanner"/>) for now, the route on the city map later. Its
/// distances are full-width road; the junctions come on top (<see cref="RouteProgress"/>).
/// </summary>
/// <remarks>
/// A wrong fork leads onto a detour of <see cref="DetourLength"/>, which ends in a split of its own: its correct fork
/// goes back to the main route where the split was left, the other onto another detour. So every detour adds
/// <see cref="DetourLength"/>, and the main route goes on as if the split had been taken the right way.
/// </remarks>
public sealed record RoutePlan
{
    private RoutePlan(float mainLength, float detourLength, float minGap, ImmutableList<PlannedSplit> splits)
    {
        MainLength = mainLength;
        DetourLength = detourLength;
        MinGap = minGap;
        Splits = splits;
    }

    /// <summary>How long the main route's full-width road is, from where the bike starts to the target.</summary>
    public float MainLength { get; }

    /// <summary>How far a wrong fork goes before the road splits again; what every detour adds to the route.</summary>
    public float DetourLength { get; }

    /// <summary>How close together two splits, or a split and either end of the route, may be at least.</summary>
    public float MinGap { get; }

    /// <summary>The splits along the main route, in the order the bike comes to them.</summary>
    public ImmutableList<PlannedSplit> Splits { get; }

    /// <summary>A route of <paramref name="mainLength"/> that never splits.</summary>
    public static RoutePlan Straight(float mainLength) => Create(mainLength, 0, 0, []);

    /// <summary>
    /// A route of <paramref name="mainLength"/> that splits exactly where <paramref name="splits"/> say, in order, none
    /// left out (<see cref="RoutePlanner.Evenly"/>).
    /// </summary>
    internal static RoutePlan Planned(float mainLength, float detourLength, ImmutableList<PlannedSplit> splits) =>
        new(mainLength, detourLength, 0, splits);

    /// <summary>
    /// A route of <paramref name="mainLength"/> that splits where <paramref name="splits"/> say. The road needs room
    /// around every split, so splits are taken in order and one closer than <paramref name="minGap"/> to the start, the
    /// target or the split before it is left out. A detour is at least <paramref name="minGap"/> long, so its own split
    /// has room too.
    /// </summary>
    public static RoutePlan Create(float mainLength, float detourLength, float minGap, IEnumerable<PlannedSplit> splits)
    {
        var length = float.IsFinite(mainLength) ? MathF.Max(mainLength, 0) : 0;
        var gap = float.IsFinite(minGap) ? MathF.Max(minGap, 0) : 0;
        var detour = float.IsFinite(detourLength) ? MathF.Max(detourLength, gap) : gap;

        var kept = ImmutableList.CreateBuilder<PlannedSplit>();
        var previous = 0f;
        foreach (var split in splits.Where(split => float.IsFinite(split.MainDistance)).OrderBy(split => split.MainDistance))
        {
            if (split.MainDistance - previous < gap || length - split.MainDistance < gap || split.MainDistance <= 0)
                continue;
            kept.Add(split);
            previous = split.MainDistance;
        }

        return new RoutePlan(length, detour, gap, kept.ToImmutable());
    }
}

/// <summary>How the route of a drive splits, in metres.</summary>
public sealed record SplitSettings
{
    /// <summary>
    /// How far a wrong fork goes, along full-width road, before the road splits again; what every detour adds to the
    /// route.
    /// </summary>
    public float DetourLength { get; init; } = 1000f;

    /// <summary>These settings with every value in a range splits can be spread with.</summary>
    public SplitSettings Sanitized() => this with { DetourLength = MathF.Max(DetourLength, 0) };
}

/// <summary>
/// Plans a drive's route from what it is asked for: how far it goes and how many times it splits. The distance is
/// full-width road only; a junction (the branches of a split and how they join up again) comes on top of it, as it is
/// built (<see cref="RouteProgress.Junctions"/>). So the forks always fit, however many there are: they divide the
/// distance into equal full-width stretches. Which fork of each split is correct is picked from a seed.
/// </summary>
public static class RoutePlanner
{
    /// <summary>
    /// A route of <paramref name="distance"/> metres of full-width road that splits <paramref name="forks"/> times, the
    /// <c>i</c>-th split <c>distance · (i + 1) / (forks + 1)</c> along it; the correct fork of each is picked from
    /// <paramref name="seed"/>. A wrong fork adds <paramref name="detourLength"/>.
    /// </summary>
    public static RoutePlan Evenly(int forks, float distance, float detourLength, int seed)
    {
        var length = float.IsFinite(distance) ? MathF.Max(distance, 0) : 0;
        // A drive that goes nowhere has nowhere to split.
        if (forks <= 0 || length <= 0)
            return RoutePlan.Straight(length);
        var splits = Enumerable.Range(0, forks)
            .Select(index => new PlannedSplit(length * (index + 1) / (forks + 1), Correct(seed, index)))
            .ToImmutableList();
        return RoutePlan.Planned(length, float.IsFinite(detourLength) ? MathF.Max(detourLength, 0) : 0, splits);
    }

    /// <summary>Which fork of split <paramref name="index"/> is correct, from <paramref name="seed"/> (SplitMix64).</summary>
    private static ForkSide Correct(int seed, int index)
    {
        var x = unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ ((ulong)index + 1) * 0xC2B2AE3D27D4EB4FUL);
        x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL);
        x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
        x ^= x >> 31;
        return (x & 1) == 0 ? ForkSide.Near : ForkSide.Far;
    }
}
