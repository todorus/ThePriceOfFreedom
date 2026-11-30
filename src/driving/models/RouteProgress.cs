namespace InteractiveFiction.Driving.Models;

/// <summary>A fork the bike took.</summary>
/// <param name="SplitIndex">Which split of the main route it was at, in <see cref="RoutePlan.Splits"/>.</param>
/// <param name="DetourDepth">How many detours deep the bike was when it came to the split: 0 on the main route.</param>
/// <param name="Taken">The fork it took.</param>
/// <param name="Correct">Whether that fork goes (back) to the main route.</param>
/// <param name="AddedDistance">How much the fork added to the route: the plan's detour length for a wrong one, else 0.</param>
public readonly record struct ForkTaken(int SplitIndex, int DetourDepth, ForkSide Taken, bool Correct, float AddedDistance);

/// <summary>
/// How far along its <see cref="RoutePlan"/> a drive has come: which split is next, how many detours deep the bike is,
/// and how far the detours and the junctions have pushed the target back.
/// </summary>
/// <remarks>
/// Distances here are <em>path distances</em>: how far along the road the bike rides, in the direction of travel,
/// from where it starts. On the main route a path distance is a main-route distance plus every detour taken so far,
/// plus every junction passed: a split's branch, and how it joins up again, are not part of the plan's distance, which
/// is full-width road only. A junction's length follows from the road built (<see cref="Take"/>).
/// <para>
/// A detour that leaves split <c>k</c> ends in a split of its own, exactly <see cref="RoutePlan.DetourLength"/> further
/// on: there the road splits as it did at <c>k</c>, with the same fork correct, and the correct fork goes on as if
/// <c>k</c> had been taken the right way. So the next split is always split <c>k</c> of the plan, at its main-route
/// distance plus <see cref="Added"/> and <see cref="Junctions"/>, whether or not the bike is on a detour.
/// </para>
/// </remarks>
/// <param name="Plan">The route.</param>
/// <param name="NextSplit">The index of the next split in <see cref="RoutePlan.Splits"/>; their count once all are behind.</param>
/// <param name="DetourDepth">How many wrong forks in a row the bike has taken at the next split: 0 on the main route.</param>
/// <param name="Added">How much every detour taken so far has added to the route.</param>
public sealed record RouteProgress(RoutePlan Plan, int NextSplit, int DetourDepth, float Added)
{
    /// <summary>A drive about to start on <paramref name="plan"/>.</summary>
    public static RouteProgress Start(RoutePlan plan) => new(plan, 0, 0, 0);

    /// <summary>Whether the bike is on a detour.</summary>
    public bool OnDetour => DetourDepth > 0;

    /// <summary>How long every junction passed so far is, along the road the bike took through it.</summary>
    public float Junctions { get; init; }

    /// <summary>Where the last junction passed ends, as a path distance; none before the first.</summary>
    public float JunctionEnd { get; init; } = float.NegativeInfinity;

    /// <summary>Where the target is, as a path distance.</summary>
    public float Target => Plan.MainLength + Added + Junctions;

    /// <summary>The next split, or none once every split is behind.</summary>
    public PlannedSplit? Upcoming => NextSplit < Plan.Splits.Count ? Plan.Splits[NextSplit] : null;

    /// <summary>Where the road next splits, as a path distance, or none once every split is behind.</summary>
    public float? NextForkAt => Upcoming is { } split ? split.MainDistance + Added + Junctions : null;

    /// <summary>
    /// How far a bike at <paramref name="path"/> still has to go along full-width road, taking every fork the right way;
    /// never below 0. A junction is no distance: from where the road splits to where the branch taken is full width
    /// again, it stays the same. At and past the target it is 0, even with splits still ahead, such as when a drive is
    /// skipped to its target.
    /// </summary>
    public float Remaining(float path)
    {
        if (Arrived(path))
            return 0;
        var counted = NextForkAt is { } fork ? MathF.Min(path, fork) : path;
        return MathF.Max(Target - MathF.Max(counted, JunctionEnd), 0);
    }

    /// <summary>Whether a bike at <paramref name="path"/> has reached the target.</summary>
    public bool Arrived(float path) => path >= Target;

    /// <summary>
    /// The progress once the bike takes <paramref name="side"/> at the next split, through a junction of
    /// <paramref name="junction"/> metres, and what that fork was. The junction pushes the target back by its length. A
    /// correct fork moves on to the next split of the plan; a wrong one leads onto a detour and pushes the target back by
    /// the plan's detour length too.
    /// </summary>
    /// <exception cref="InvalidOperationException">Every split is behind already.</exception>
    public (RouteProgress Progress, ForkTaken Fork) Take(ForkSide side, float junction = 0)
    {
        if (Upcoming is not { } split || NextForkAt is not { } at)
            throw new InvalidOperationException("The route has no split left to take.");

        var length = float.IsFinite(junction) ? MathF.Max(junction, 0) : 0;
        var through = this with { Junctions = Junctions + length, JunctionEnd = at + length };
        if (side == split.Correct)
            return (through with { NextSplit = NextSplit + 1, DetourDepth = 0 },
                new ForkTaken(NextSplit, DetourDepth, side, true, 0));

        var added = Plan.DetourLength;
        return (through with { DetourDepth = DetourDepth + 1, Added = Added + added },
            new ForkTaken(NextSplit, DetourDepth, side, false, added));
    }
}
