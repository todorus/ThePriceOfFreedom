using System.Collections.Immutable;
using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// Builds a drive's road as the bike goes. A route can split again and again for as long as the bike keeps taking the
/// wrong fork, so the road is never built in one go: it is always built up to and through the next split, both its
/// branches and how each joins up again, and once the bike has taken a fork (<see cref="Take"/>) it is built on from
/// there through the split after. The same route, settings and forks always give the same road.
/// </summary>
/// <remarks>
/// <para>
/// <b>A split.</b> A full-width section (<see cref="SectionRole.Trunk"/>) ends, and its lanes divide: the near half onto
/// a branch that bends towards screen down, the far half onto one that bends towards screen up. Both are laid out
/// around a shared frame that carries on from the trunk: they start side by side, exactly where their lanes were, and
/// ease apart until they are <see cref="JunctionSettings.Spread"/> further apart at their end. Until their walls meet
/// (the nose), the road between them is one surface.
/// </para>
/// <para>
/// <b>A join.</b> At its end a branch becomes a full-width highway again, on its outer side, away from the other
/// branch: it widens, new lanes opening beside it, or another road (a <see cref="SectionRole.Feeder"/>) comes in from
/// out of sight and merges with it. On a detour, the branch that goes back to the main route always merges: the road
/// it merges with is the main route.
/// </para>
/// <para>
/// Every road is generated in the order the journey drives it, and every spine still runs towards screen right
/// (<see cref="RoadFrame"/>), so both directions of travel work alike.
/// </para>
/// </remarks>
public static class RouteGenerator
{
    private const ulong SpineSalt = 101;
    private const ulong JoinSalt = 102;

    /// <summary>Whether a highway with this cross-section can split in two: it needs an even number of lanes.</summary>
    public static bool CanSplit(HighwayLayout layout)
    {
        var lanes = layout.Sanitized().LaneCount;
        return lanes >= 2 && lanes % 2 == 0;
    }

    /// <summary>
    /// The road as the drive starts: from <see cref="RouteSettings.StartInset"/> behind where the bike starts to the
    /// first split and through it; or, on a route that never splits, to the target and
    /// <see cref="RouteSettings.RunOut"/> beyond.
    /// </summary>
    public static RouteNetwork Start(RouteProgress progress, RouteSettings settings, TravelDirection direction)
    {
        var network = RouteNetwork.Empty(direction, settings.Layout);
        var inset = MathF.Max(settings.StartInset, 0);
        var forkAt = CanSplit(settings.Layout) ? progress.NextForkAt : null;
        var end = forkAt ?? progress.Target + MathF.Max(settings.RunOut, 0);
        (network, var trunk) = AddTrunk(
            network, settings, null, 0, -inset, end + inset, null, true, forkAt is null);
        if (forkAt is not null)
            network = AddFork(network, settings, progress, trunk);
        return network with { Revision = 1 };
    }

    /// <summary>
    /// The road once the bike has taken <paramref name="side"/> at <paramref name="forkId"/>, with
    /// <paramref name="progress"/> how far along its route that leaves it. The branch not taken is closed off at its end,
    /// out of sight, and the road is built on from the branch taken, through the next split; or, with no split left, to
    /// the target and the run-out beyond. A fork already taken leaves the road as it is.
    /// </summary>
    public static RouteNetwork Take(
        RouteNetwork network, RouteSettings settings, RouteProgress progress, int forkId, ForkSide side)
    {
        if (!network.Forks.TryGetValue(forkId, out var fork) || fork.Taken is not null)
            return network;

        var layout = network.Layout;
        var half = layout.LaneCount / 2;
        var width = half * layout.LaneWidth;
        var sign = side.Sign();

        var untaken = fork.Branch(side.Other());
        if (network.Sections.TryGetValue(untaken.Section, out var dead))
        {
            var cap = untaken.Join == JoinKind.Merge
                ? RoadPieces.Cap(true, side.Other().Sign() * width / 2, layout.LaneCount, layout)
                : RoadPieces.Cap(true, 0, half, layout);
            network = network with { Pieces = network.Pieces.Add(new RoadPiece(dead.Id, dead.Frame, dead.Length, dead.Length, [cap])) };
        }

        var taken = fork.Branch(side);
        var branch = network.Sections[taken.Section];
        var forkAt = progress.NextForkAt;
        var end = forkAt ?? progress.Target + MathF.Max(settings.RunOut, 0);
        var start = branch.Frame.PointAt(branch.Length, sign * width / 2);

        // The branch's lanes are the trunk's on the branch's own side; the merging road's, or the new lanes, the outer side.
        var branchFirst = side == ForkSide.Far ? 0 : half;
        var outerFirst = side == ForkSide.Far ? half : 0;
        var inherited = new int?[layout.LaneCount];
        for (var lane = 0; lane < half; lane++)
        {
            inherited[branchFirst + lane] = branch.TrackOf(lane);
            if (taken.Feeder is { } merging && network.Sections.TryGetValue(merging, out var feederSection))
                inherited[outerFirst + lane] = feederSection.TrackOf(lane);
        }

        (network, var trunk) = AddTrunk(
            network, settings, start, branch.Frame.Heading(branch.Length), branch.PathEnd, MathF.Max(end - branch.PathEnd, 1),
            taken.Join == JoinKind.Widen ? side : null, false, forkAt is null, inherited);
        var links = network.Links.ToBuilder();
        for (var lane = 0; lane < half; lane++)
        {
            links.Add(new LaneLink(branch.Id, lane, trunk.Id, branchFirst + lane));
            if (taken.Feeder is { } feeder && network.Sections.ContainsKey(feeder))
                links.Add(new LaneLink(feeder, lane, trunk.Id, outerFirst + lane));
        }

        network = network with
        {
            Links = links.ToImmutable(),
            Forks = network.Forks.SetItem(fork.Id, fork with { Taken = side }),
        };
        if (forkAt is not null)
            network = AddFork(network, settings, progress, trunk);
        return network with { Revision = network.Revision + 1 };
    }

    /// <summary>
    /// The road as far as the bike can see from where it starts: only the section the drive starts on, as revision 0,
    /// so the road through the first split is a later revision of it. A road that never splits is all one section, and
    /// is already that.
    /// </summary>
    public static RouteNetwork Opening(RouteNetwork network)
    {
        if (network.Sections.Count <= 1)
            return network;
        var first = network.First;
        return network with
        {
            Sections = ImmutableSortedDictionary<int, RoadSection>.Empty.Add(first.Id, first),
            TrackRanks = network.TrackRanks.RemoveRange(network.TrackRanks.Keys.Where(track => !first.Tracks.Contains(track))),
            Pieces = network.Pieces.RemoveAll(piece => piece.Owner != first.Id),
            Links = [],
            Forks = ImmutableSortedDictionary<int, Fork>.Empty,
            Revision = 0,
        };
    }

    /// <summary>
    /// The road without every section that ends more than <paramref name="keepBehind"/> behind
    /// <paramref name="path"/>, and what belongs to them.
    /// </summary>
    public static RouteNetwork Prune(RouteNetwork network, float path, float keepBehind)
    {
        var gone = network.Sections.Values.Where(section => section.PathEnd < path - keepBehind).Select(s => s.Id).ToHashSet();
        if (gone.Count == 0)
            return network;

        var sections = network.Sections.RemoveRange(gone);
        var used = sections.Values.SelectMany(section => section.Tracks).ToHashSet();
        return network with
        {
            Sections = sections,
            TrackRanks = network.TrackRanks.RemoveRange(network.TrackRanks.Keys.Where(track => !used.Contains(track))),
            Pieces = network.Pieces.RemoveAll(piece => gone.Contains(piece.Owner)),
            Links = network.Links.RemoveAll(link => gone.Contains(link.FromSection) || gone.Contains(link.ToSection)),
            Forks = network.Forks.RemoveRange(network.Forks.Values
                .Where(fork => gone.Contains(fork.Near.Section) && gone.Contains(fork.Far.Section)).Select(f => f.Id)),
            Revision = network.Revision + 1,
        };
    }

    /// <summary>The heading a journey runs at: 0 to screen right, π to screen left.</summary>
    public static float Course(TravelDirection direction) => direction == TravelDirection.Left ? MathF.PI : 0;

    private static (RouteNetwork, RoadSection) AddTrunk(
        RouteNetwork network,
        RouteSettings settings,
        Vector2? start,
        float heading,
        float pathStart,
        float length,
        ForkSide? widen,
        bool capStart,
        bool capEnd,
        int?[]? inherited = null)
    {
        var layout = network.Layout;
        var lanes = layout.LaneCount;
        var id = network.NextId;
        (network, var tracks) = Tracks(network, lanes, lane => inherited?[lane], lane => lane);
        var spine = settings.Spine.Sanitized();
        // The road the drive starts on is the highway of a drive that never splits: from the origin towards screen
        // right, the way the journey runs or against it. Every other road carries on from the one before it.
        var frame = start is { } from
            ? RoadFrame.Through(
                SpineGenerator.Continue(from, heading, Course(network.Direction), length, spine, Seed(spine.Seed, id, SpineSalt)),
                network.Direction, spine.SampleSpacing, length, new Vector2(MathF.Cos(heading), MathF.Sin(heading)))
            : new RoadFrame(SpineGenerator.Generate(spine with { Length = length }), network.Direction);
        var widenLength = MathF.Min(settings.Junction.Sanitized().WidenLength, frame.Length);

        var pieces = new List<RoadPiece>();
        var starts = Enumerable.Repeat(0f, lanes).ToArray();
        var plainFrom = 0f;
        if (widen is { } side)
        {
            pieces.Add(new RoadPiece(id, frame, 0, widenLength, Widening(side, widenLength, layout)));
            var first = side == ForkSide.Far ? lanes / 2 : 0;
            for (var lane = first; lane < first + lanes / 2; lane++)
                starts[lane] = widenLength;
            plainFrom = widenLength;
        }

        if (plainFrom < frame.Length || pieces.Count == 0)
            pieces.Add(new RoadPiece(id, frame, plainFrom, frame.Length, RoadPieces.Plain(Taper.Constant(0), lanes, layout)));
        if (capStart)
            pieces[0] = pieces[0] with { Elements = pieces[0].Elements.Add(RoadPieces.Cap(false, 0, lanes, layout)) };
        if (capEnd)
            pieces[^1] = pieces[^1] with { Elements = pieces[^1].Elements.Add(RoadPieces.Cap(true, 0, lanes, layout)) };

        var section = new RoadSection(id, SectionRole.Trunk, frame, lanes, pathStart, [.. starts]) { Tracks = tracks };
        return (network with
        {
            Sections = network.Sections.Add(id, section),
            Pieces = network.Pieces.AddRange(pieces),
            NextId = id + 1,
        }, section);
    }

    /// <summary>A branch, whose lanes are a trunk's on <paramref name="side"/>'s other half, widening on <paramref name="side"/>.</summary>
    private static ImmutableList<PieceElement> Widening(ForkSide side, float length, HighwayLayout layout)
    {
        var g = side.Sign();
        var width = layout.LaneCount / 2 * layout.LaneWidth;
        var shoulder = layout.ShoulderWidth;
        var outer = new Taper(g * shoulder, g * (width + shoulder), 0, length);
        var inner = Taper.Constant(-g * (width + shoulder));
        var (low, high) = g > 0 ? (inner, outer) : (outer, inner);
        return
        [
            new SurfaceElement(low, high),
            new WallElement(low, -1),
            new WallElement(high, 1),
            .. RoadPieces.Lines(Taper.Constant(-g * width / 2), layout.LaneCount / 2, layout),
            new LineElement(new Taper(0, g * width, 0, length), false),
        ];
    }

    /// <summary>
    /// Where the branches' walls meet, they close in on a rounded nose, so a bike that runs into it glances off into a
    /// branch: a half round across the start of both walls, from the inner face of one to the other's.
    /// </summary>
    private static NoseElement Nose(RoadFrame zone, Vector2 one, Vector2 other)
    {
        var (a, b) = (zone.Project(one), zone.Project(other));
        return new NoseElement((a.Distance + b.Distance) / 2, (a.Offset + b.Offset) / 2, Vector2.Distance(one, other) / 2);
    }

    private static RouteNetwork AddFork(RouteNetwork network, RouteSettings settings, RouteProgress progress, RoadSection parent)
    {
        var split = progress.Upcoming!.Value;
        var layout = network.Layout;
        var junction = settings.Junction.Sanitized();
        var spine = settings.Spine.Sanitized();
        var half = layout.LaneCount / 2;
        var width = half * layout.LaneWidth;
        var wall = layout.ShoulderWidth + layout.WallThickness;
        var length = junction.BranchLength;
        var spread = junction.Spread;
        var id = network.NextId;

        var zoneControls = SpineGenerator.Continue(
            parent.Frame.PointAt(parent.Length, 0), parent.Frame.Heading(parent.Length), Course(network.Direction),
            length, spine, Seed(spine.Seed, id, SpineSalt));
        var zone = RoadFrame.Through(zoneControls, network.Direction, spine.SampleSpacing, length, parent.Frame.Forward(parent.Length));
        var zoneNose = Taper.InverseSmooth(2 * wall / spread) * zone.Length;
        network = network with { NextId = id + 1 };

        var pieces = new List<RoadPiece>();
        var links = new List<LaneLink>();
        var branches = new Dictionary<ForkSide, ForkBranch>();
        var noseCorners = new List<Vector2>();
        foreach (var side in new[] { ForkSide.Near, ForkSide.Far })
        {
            var g = side.Sign();
            var centre = new Taper(g * width / 2, g * (width / 2 + spread / 2), 0, zone.Length);
            var frame = RoadFrame.Through(
                Samples(zone, centre, 0, zone.Length, spine.SampleSpacing), network.Direction, spine.SampleSpacing, null, zone.Forward(0));
            var nose = frame.Project(zone.PointAt(zoneNose, centre.At(zoneNose))).Distance;
            // Where the inner face of the wall towards the other branch starts.
            noseCorners.Add(frame.PointAt(nose, -g * (width / 2 + layout.ShoulderWidth)));
            var merge = (progress.OnDetour && side == split.Correct)
                        || TrafficPattern.Unit(junction.Seed, id, (long)side, JoinSalt) < junction.MergeChance;

            var branchId = network.NextId;
            var first = side == ForkSide.Near ? 0 : half;
            var branch = new RoadSection(branchId, SectionRole.Branch, frame, half, parent.PathEnd, [.. new float[half]])
            {
                Tracks = [.. Enumerable.Range(0, half).Select(lane => parent.TrackOf(first + lane))],
            };
            network = network with { Sections = network.Sections.Add(branchId, branch), NextId = branchId + 1 };
            for (var lane = 0; lane < half; lane++)
                links.Add(new LaneLink(parent.Id, (side == ForkSide.Near ? 0 : half) + lane, branchId, lane));

            // The wall towards the other branch starts at the nose; towards a merging road, it stops where they meet.
            var innerCaps = (Start: true, End: false);
            int? feederId = null;
            var end = frame.Length;
            if (merge)
            {
                var from = MathF.Max(frame.Length - junction.FeederLength, nose);
                var feederOffset = new Taper(g * (width + spread), g * width, from, frame.Length);
                var feederFrame = RoadFrame.Through(
                    Samples(frame, feederOffset, from, frame.Length, spine.SampleSpacing), network.Direction, spine.SampleSpacing);
                var meet = from + Taper.InverseSmooth(1 - 2 * wall / spread) * (frame.Length - from);
                var feederNose = feederFrame.Project(frame.PointAt(meet, feederOffset.At(meet))).Distance;
                end = meet;

                feederId = network.NextId;
                var joins = side == ForkSide.Far ? half : 0;
                (network, var feederTracks) = Tracks(network, half, _ => null, lane => joins + lane);
                var feeder = new RoadSection(
                    feederId.Value, SectionRole.Feeder, feederFrame, half, branch.PathEnd - feederFrame.Length, [.. new float[half]])
                {
                    Tracks = feederTracks,
                };
                network = network with { Sections = network.Sections.Add(feederId.Value, feeder), NextId = feederId.Value + 1 };

                var feederCaps = (Start: false, End: true);
                pieces.Add(new RoadPiece(feederId.Value, feederFrame, 0, feederNose,
                [
                    .. RoadPieces.Plain(Taper.Constant(0), half, layout,
                        g > 0 ? feederCaps : default, g > 0 ? default : feederCaps),
                    RoadPieces.Cap(false, 0, half, layout),
                ]));

                var edge = width / 2 + layout.ShoulderWidth;
                var (low, high) = g > 0
                    ? (Taper.Constant(-edge), feederOffset + edge)
                    : (feederOffset - edge, Taper.Constant(edge));
                pieces.Add(new RoadPiece(branchId, frame, meet, frame.Length,
                [
                    new SurfaceElement(low, high),
                    new WallElement(low, -1),
                    new WallElement(high, 1),
                    .. RoadPieces.Lines(Taper.Constant(0), half, layout),
                    .. RoadPieces.Lines(feederOffset, half, layout),
                ]));
            }

            var outerCaps = (Start: false, End: merge);
            pieces.Add(new RoadPiece(branchId, frame, nose, end, RoadPieces.Plain(
                Taper.Constant(0), half, layout,
                g > 0 ? innerCaps : outerCaps,
                g > 0 ? outerCaps : innerCaps)));

            branches[side] = new ForkBranch(branchId, nose, merge ? JoinKind.Merge : JoinKind.Widen, feederId);
        }

        // Up to the nose the branches share one surface, between the outer walls.
        var outer = new Taper(width + layout.ShoulderWidth, width + layout.ShoulderWidth + spread / 2, 0, zone.Length);
        pieces.Add(new RoadPiece(parent.Id, zone, 0, zoneNose,
        [
            new SurfaceElement(-outer, outer),
            new WallElement(-outer, -1),
            new WallElement(outer, 1),
            Nose(zone, noseCorners[0], noseCorners[1]),
            .. RoadPieces.Lines(new Taper(-width / 2, -(width / 2 + spread / 2), 0, zone.Length), half, layout),
            .. RoadPieces.Lines(new Taper(width / 2, width / 2 + spread / 2, 0, zone.Length), half, layout),
        ]));

        var fork = new Fork(
            id, progress.NextSplit, progress.DetourDepth, split.Correct, parent.PathEnd, parent.Id, zone, zoneNose,
            branches[ForkSide.Near], branches[ForkSide.Far]) { Spread = spread };
        return network with
        {
            Pieces = network.Pieces.AddRange(pieces),
            Links = network.Links.AddRange(links),
            Forks = network.Forks.Add(id, fork),
        };
    }

    /// <summary>
    /// The tracks of <paramref name="lanes"/> lanes: the one each lane carries on, or a new one, keeping the speed of the
    /// full-width lane <paramref name="rank"/> says.
    /// </summary>
    private static (RouteNetwork, ImmutableArray<int>) Tracks(
        RouteNetwork network, int lanes, Func<int, int?> carried, Func<int, int> rank)
    {
        var tracks = ImmutableArray.CreateBuilder<int>(lanes);
        var ranks = network.TrackRanks.ToBuilder();
        var next = network.NextTrack;
        for (var lane = 0; lane < lanes; lane++)
        {
            if (carried(lane) is { } track && track >= 0)
            {
                tracks.Add(track);
                continue;
            }

            ranks[next] = rank(lane);
            tracks.Add(next++);
        }

        return (network with { TrackRanks = ranks.ToImmutable(), NextTrack = next }, tracks.MoveToImmutable());
    }

    /// <summary>Points along <paramref name="frame"/> from <paramref name="from"/> to <paramref name="to"/>, at <paramref name="offset"/>.</summary>
    private static List<Vector2> Samples(RoadFrame frame, Taper offset, float from, float to, float spacing)
    {
        var points = new List<Vector2>();
        for (var t = from; ; t += spacing)
        {
            var at = MathF.Min(t, to);
            points.Add(frame.PointAt(at, offset.At(at)));
            if (at >= to)
                break;
        }

        return points;
    }

    private static int Seed(int seed, int id, ulong salt) => (int)(TrafficPattern.Unit(seed, id, 0, salt) * int.MaxValue);
}
