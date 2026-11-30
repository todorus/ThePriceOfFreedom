namespace InteractiveFiction.Driving.Models;

/// <summary>Everything a drive is set up with: the highway and its splits, the bike, the camera and how the drive ends.</summary>
public sealed record DrivingSettings(
    SpineSettings Spine,
    HighwayLayout Layout,
    BikeSettings Bike,
    CameraSettings Camera,
    ArrivalSettings Arrival)
{
    public static readonly DrivingSettings Default = new(new(), new(), new(), new(), new());

    /// <summary>Where, and how often, the route splits.</summary>
    public SplitSettings Splits { get; init; } = new();

    /// <summary>How the road splits, merges and widens.</summary>
    public JunctionSettings Junction { get; init; } = new();

    /// <summary>
    /// These settings for the drive seeded with <paramref name="seed"/>: the highway's spine and its junctions each take
    /// their own seed from it (<see cref="DriveSeed"/>).
    /// </summary>
    public DrivingSettings Seeded(int seed) => this with
    {
        Spine = Spine with { Seed = DriveSeed.For(seed, DriveSeedPart.Spine) },
        Junction = Junction with { Seed = DriveSeed.For(seed, DriveSeedPart.Junction) },
    };

    /// <summary>How the road is built from these settings.</summary>
    public RouteSettings ToRouteSettings() => new(
        Spine, Layout, Junction, Bike.Sanitized().StartDistance, Arrival.Sanitized().RunOut);
}

/// <summary>
/// A drive, ready to start or under way: its road as far as it is built, how far along its route the bike has come,
/// which way the journey runs, and how everything on it behaves. Every part of the driving scene starts from it. It
/// changes only when the bike takes a fork (<see cref="Take"/>) and the road is built on, or when the road far behind
/// the bike is dropped (<see cref="Prune"/>); every change is a new drive, with a newer
/// <see cref="RouteNetwork.Revision"/>.
/// </summary>
/// <remarks>
/// Distances along the drive are <em>path distances</em>: how far the bike has ridden along the road, from where it
/// starts (0), whichever forks it took. The target is <see cref="Distance"/> away, plus every detour taken.
/// </remarks>
/// <param name="Network">The road.</param>
/// <param name="Progress">How far along its route the bike has come.</param>
/// <param name="Direction">Which way the journey, and all traffic, runs.</param>
/// <param name="Settings">How the highway is laid out and how everything on it behaves.</param>
/// <param name="Start">Where the bike starts: in its start lane, its start inset into the road.</param>
public sealed record Drive(
    RouteNetwork Network,
    RouteProgress Progress,
    TravelDirection Direction,
    DrivingSettings Settings,
    RoutePoint Start)
{
    /// <summary>Tells this drive and every later version of it apart from another drive played in the same scene.</summary>
    public int Generation { get; init; }

    /// <summary>
    /// The seed the drive was laid out from (<see cref="Generate(DrivingSettings, TravelDirection, float, int)"/>). Every
    /// part of the scene that lays something out along it takes its own seed from it (<see cref="SeedFor"/>).
    /// </summary>
    public int Seed { get; init; }

    /// <summary>The seed of <paramref name="part"/> of this drive.</summary>
    public int SeedFor(DriveSeedPart part) => DriveSeed.For(Seed, part);

    /// <summary>How long the bike has to reach the target; none for a drive without a deadline.</summary>
    public TimeSpan? TimeLimit { get; init; }

    /// <summary>How many changes the road has seen; a later version of the same drive has a higher one.</summary>
    public int Revision => Network.Revision;

    /// <summary>The full-width highway's cross-section.</summary>
    public HighwayLayout Layout => Network.Layout;

    /// <summary>
    /// Whether this is a later version of <paramref name="current"/>: the same drive, with a newer road. A part playing
    /// <paramref name="current"/> takes it; an older or another drive's version, arriving late, it ignores.
    /// </summary>
    public bool Updates(Drive? current) =>
        current is not null && Generation == current.Generation && Revision > current.Revision;

    /// <summary>How long the main route is, from where the bike starts to the target; never negative.</summary>
    public float Distance => Progress.Plan.MainLength;

    /// <summary>The section the drive starts on, while the road still holds it.</summary>
    public RoadSection? StartSection => Network.Sections.GetValueOrDefault(Start.Section);

    /// <summary>
    /// The spine of the section the drive starts on: the whole highway on a route that never splits, up to the first
    /// split otherwise.
    /// </summary>
    public HighwaySpine Spine => (StartSection ?? Network.First).Frame.Spine;

    /// <summary>Where along <see cref="Spine"/> the bike starts.</summary>
    public float StartDistance => (StartSection ?? Network.First).Frame.SpineDistance(Start.T);

    /// <summary>How the road is built.</summary>
    public RouteSettings Route => Settings.ToRouteSettings();

    /// <summary>
    /// How far the bike, at <paramref name="path"/>, still has to go to reach the target, taking every fork the right
    /// way from here; 0 once it is there or past it.
    /// </summary>
    public float Remaining(float path) => Progress.Remaining(path);

    /// <summary>Whether the bike, at <paramref name="path"/>, has reached the target.</summary>
    public bool Arrived(float path) => Progress.Arrived(path);

    /// <summary>
    /// The fork the bike at <paramref name="point"/> has taken for good: it is on a branch of the open split, past where
    /// its wall meets the other branch's. None while it can still go either way.
    /// </summary>
    public ForkSide? Committed(RoutePoint point)
    {
        if (Network.OpenFork is not { } fork || fork.SideOf(point.Section) is not { } side)
            return null;
        return point.T >= fork.Branch(side).Nose ? side : null;
    }

    /// <summary>
    /// The drive once the bike has taken <paramref name="side"/> at the open split, and what that fork was; none when
    /// no split is open. The road is built on from the branch taken. The junction, from the split to where the branch
    /// taken is full width again, comes on top of the drive's distance (<see cref="JunctionLength"/>).
    /// </summary>
    public (Drive Drive, ForkTaken Fork)? Take(ForkSide side)
    {
        if (Network.OpenFork is not { } fork || Progress.Upcoming is null)
            return null;
        var (progress, taken) = Progress.Take(side, JunctionLength(fork, side));
        var network = RouteGenerator.Take(Network, Route, progress, fork.Id, side);
        return (this with { Network = network, Progress = progress }, taken);
    }

    /// <summary>
    /// This drive as the bike starts it: only the road it starts on, as far as it can see from there. The road through
    /// the first split comes after, as this drive, the way the road built on comes when the bike takes a fork, so the
    /// scene can show the start at once and take in the rest over the first frames. The drive itself on a road that
    /// never splits.
    /// </summary>
    public Drive Opening()
    {
        var network = RouteGenerator.Opening(Network);
        return ReferenceEquals(network, Network) ? this : this with { Network = network };
    }

    /// <summary>
    /// What this drive becomes on either side of its open split (<see cref="ForkOutcomes"/>): the fork taken
    /// (<see cref="Take"/>), and the road more than <paramref name="keepBehind"/> behind the branch's nose dropped
    /// (<see cref="Prune"/>). It is dropped behind the nose, where the fork is taken for good, rather than behind
    /// wherever the bike is by then, so both are known before the bike gets there, and the same forks always leave the
    /// same road. None when no split is open.
    /// </summary>
    public ForkOutcomes? Outcomes(float keepBehind)
    {
        if (Network.OpenFork is not { } fork || Take(ForkSide.Near) is not { } near || Take(ForkSide.Far) is not { } far)
            return null;
        return new ForkOutcomes(Pruned(near, fork, ForkSide.Near), Pruned(far, fork, ForkSide.Far));

        (Drive, ForkTaken) Pruned((Drive Drive, ForkTaken Fork) taken, Fork split, ForkSide side)
        {
            var branch = split.Branch(side);
            var nose = Network.Sections[branch.Section].PathStart + branch.Nose;
            return (taken.Drive.Prune(nose, keepBehind), taken.Fork);
        }
    }

    /// <summary>The drive without the road more than <paramref name="keepBehind"/> behind <paramref name="path"/>.</summary>
    public Drive Prune(float path, float keepBehind)
    {
        var network = RouteGenerator.Prune(Network, path, keepBehind);
        return ReferenceEquals(network, Network) ? this : this with { Network = network };
    }

    /// <summary>
    /// How long the junction of <paramref name="fork"/> is along <paramref name="side"/>: its branch, and the widening
    /// after it when the branch widens to a full highway again. A branch that merges is full width where it ends.
    /// </summary>
    private float JunctionLength(Fork fork, ForkSide side)
    {
        var branch = fork.Branch(side);
        if (!Network.Sections.TryGetValue(branch.Section, out var section))
            return 0;
        return section.Length + (branch.Join == JoinKind.Widen ? Settings.Junction.Sanitized().WidenLength : 0);
    }

    /// <summary>
    /// A drive of <paramref name="distance"/> metres of full-width road that splits <paramref name="forks"/> times,
    /// evenly (<see cref="RoutePlanner.Evenly"/>); every junction comes on top of the distance. Everything that is not
    /// asked for is laid out from <paramref name="seed"/>: how the highway weaves and its junctions join up again
    /// (<see cref="DrivingSettings.Seeded"/>), which fork of each split is correct, and everything the scene lays out
    /// along it (<see cref="SeedFor"/>). The same distance, forks and seed always give the same drive. The road runs
    /// from the bike's start inset, through the first split, or, on a route that never splits, through the target and
    /// <see cref="ArrivalSettings.RunOut"/> beyond, so its end never shows. A highway that cannot split
    /// (<see cref="RouteGenerator.CanSplit"/>) has no forks.
    /// </summary>
    public static Drive Generate(DrivingSettings settings, TravelDirection direction, float distance, int forks, int seed)
    {
        var plan = RoutePlanner.Evenly(
            forks, distance, settings.Splits.Sanitized().DetourLength, DriveSeed.For(seed, DriveSeedPart.Forks));
        return Generate(settings.Seeded(seed), direction, plan) with { Seed = seed };
    }

    /// <summary>A drive along <paramref name="plan"/>, such as the route on the city map will give.</summary>
    public static Drive Generate(DrivingSettings settings, TravelDirection direction, RoutePlan plan)
    {
        var route = settings.ToRouteSettings();
        var progress = RouteProgress.Start(RouteGenerator.CanSplit(route.Layout) ? plan : RoutePlan.Straight(plan.MainLength));
        var network = RouteGenerator.Start(progress, route, direction);
        var first = network.First;
        var bike = settings.Bike.Sanitized();
        var start = network.At(first.Id, route.StartInset, network.Layout.LaneOffset(bike.StartLane));
        return new Drive(network, progress, direction, settings, start);
    }
}
