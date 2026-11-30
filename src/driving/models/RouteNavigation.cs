using System.Collections.Immutable;

namespace InteractiveFiction.Driving.Models;

/// <summary>An icon on the nav display.</summary>
/// <remarks>A lane closure (a cross) is still to come.</remarks>
public enum NavIcon
{
    /// <summary>A lane of the correct fork at the next split.</summary>
    CorrectLane = 0,

    /// <summary>A lane of the fork that leads onto a detour at the next split.</summary>
    WrongLane = 1,

    /// <summary>No split is left: the next thing ahead is the target.</summary>
    Finish = 2,
}

/// <summary>
/// What the nav display shows: how far it is to what comes next, and its icons, top to bottom; or, while it reroutes
/// after a wrong turn, only that it is rerouting.
/// </summary>
/// <param name="Distance">
/// How far, in metres, the next split or the target is, never below 0; none while the bike is in a fork, so no
/// distance is shown.
/// </param>
/// <param name="Icons">The icons, top to bottom: a lane each before a split, the finish once no split is left.</param>
public sealed record NavReadout(float? Distance, ImmutableArray<NavIcon> Icons)
{
    /// <summary>The nav display rerouting after a wrong turn: no icons, no distance, only that it is rerouting.</summary>
    public static readonly NavReadout Rerouted = new(null, []) { Rerouting = true };

    /// <summary>Whether the nav display is rerouting after a wrong turn, and shows nothing else.</summary>
    public bool Rerouting { get; init; }
}

/// <summary>The leg of the fork the bike last took: the branch it rode, from the split to where it joins up again.</summary>
/// <param name="Fork">The split, its fork taken.</param>
/// <param name="End">The path distance where the leg ends: the end of the branch, where it widens or merges again.</param>
public readonly record struct TakenLeg(Fork Fork, float End)
{
    /// <summary>Whether the bike took the wrong fork here, onto a detour.</summary>
    public bool Wrong => Fork.Taken != Fork.Correct;
}

/// <summary>
/// The nav display: what comes next on a drive, as a bike at a path distance sees it. Before a split, it is one lane
/// icon per lane of the highway, top to bottom, so the lanes of the far fork (screen up) come first, each a correct or a
/// wrong lane; once every split is behind, it is the finish. It reads the route's plan, not the road as far as it is
/// built, so it shows the next split even before the road through it is.
/// <para>
/// It keeps showing a split until the bike comes out of the leg of the fork it took, not as it takes the fork. While the
/// bike is in the fork, from where the road splits to where its leg ends, it shows no distance.
/// </para>
/// </summary>
public static class RouteNavigation
{
    private static readonly ImmutableArray<NavIcon> Finish = [NavIcon.Finish];

    /// <summary>What the nav display shows for a bike at <paramref name="path"/> on <paramref name="drive"/>.</summary>
    /// <remarks>
    /// Past where the road splits, and on down the leg of the fork taken until it ends, it still shows that split, with
    /// no distance.
    /// </remarks>
    public static NavReadout Next(Drive drive, float path)
    {
        var at = float.IsFinite(path) ? path : 0;
        if (LastLeg(drive) is { } leg && at < leg.End)
            return new NavReadout(null, Lanes(drive.Layout, leg.Fork.Correct));

        if (drive.Progress.Upcoming is not { } split || drive.Progress.NextForkAt is not { } forkAt)
            return new NavReadout(drive.Remaining(at), Finish);

        var distance = forkAt - at;
        return new NavReadout(distance > 0 ? distance : null, Lanes(drive.Layout, split.Correct));
    }

    /// <summary>
    /// The leg of the fork the bike took last, and where it ends; none before the first fork is taken, or once the road
    /// through it is dropped.
    /// </summary>
    public static TakenLeg? LastLeg(Drive drive)
    {
        if (drive.Network.Forks.Values.LastOrDefault(fork => fork.Taken is not null) is not { Taken: { } side } fork)
            return null;
        return drive.Network.Sections.TryGetValue(fork.Branch(side).Section, out var branch)
            ? new TakenLeg(fork, branch.PathEnd)
            : null;
    }

    /// <summary>
    /// One icon per lane of <paramref name="layout"/>, top to bottom: the far half of the lanes goes onto the far fork,
    /// the near half onto the near one.
    /// </summary>
    private static ImmutableArray<NavIcon> Lanes(HighwayLayout layout, ForkSide correct)
    {
        var count = layout.Sanitized().LaneCount;
        var half = count / 2;
        var lanes = ImmutableArray.CreateBuilder<NavIcon>(count);
        for (var lane = 0; lane < count; lane++)
        {
            var side = lane < half ? ForkSide.Far : ForkSide.Near;
            lanes.Add(side == correct ? NavIcon.CorrectLane : NavIcon.WrongLane);
        }

        return lanes.MoveToImmutable();
    }
}
