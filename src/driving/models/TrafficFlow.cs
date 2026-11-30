using System.Collections.Immutable;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// The highway as its traffic sees it: how cars are spawned and change lane, and the tracks they drive on. A track is a
/// line of lanes, each carrying on into the next, along which a car keeps going unless it changes lane; its cars are
/// placed by a distance along it.
/// <para>
/// On a plain highway (<see cref="Network"/> none) every lane is a track of its own, numbered as the lane, and a
/// distance is a distance along the spine, from <see cref="StartDistance"/> in the direction of travel. On a road that
/// splits (<see cref="On"/>) the tracks are the network's, and a distance is a path distance: how far along the road
/// from where the bike started.
/// </para>
/// </summary>
/// <param name="Settings">How the lanes are filled and how cars change lane.</param>
/// <param name="Layout">The highway's cross-section: its lanes and the lines between them.</param>
/// <param name="SpineLength">How long a plain highway is; cars only drive on it.</param>
/// <param name="Direction">Which way the journey, and so all traffic, runs.</param>
/// <param name="StartDistance">Where along a plain highway's spine the journey started.</param>
public sealed record TrafficRoad(
    TrafficSettings Settings,
    HighwayLayout Layout,
    float SpineLength,
    TravelDirection Direction,
    float StartDistance)
{
    /// <summary>The road that splits, or none for a plain highway.</summary>
    public RouteNetwork? Network { get; init; }

    /// <summary>The network's tracks, by id; empty for a plain highway.</summary>
    public ImmutableSortedDictionary<int, TrafficTrack> Tracks { get; init; } = ImmutableSortedDictionary<int, TrafficTrack>.Empty;

    /// <summary>The traffic of <paramref name="drive"/>'s road, as far as it is built.</summary>
    public static TrafficRoad On(TrafficSettings settings, Drive drive)
    {
        var network = drive.Network;
        var segments = new Dictionary<int, List<TrackSegment>>();
        foreach (var section in network.Sections.Values)
        {
            for (var lane = 0; lane < section.Lanes; lane++)
            {
                var track = section.TrackOf(lane);
                if (track < 0)
                    continue;
                if (!segments.TryGetValue(track, out var list))
                    segments[track] = list = [];
                list.Add(new TrackSegment(section.Id, lane, section.PathStart + section.LaneStart(lane), section.PathEnd));
            }
        }

        var s = settings.Sanitized();
        var tracks = segments.ToImmutableSortedDictionary(
            pair => pair.Key,
            pair =>
            {
                var ordered = pair.Value.OrderBy(segment => segment.From).ToImmutableList();
                var first = ordered[0];
                return new TrafficTrack(
                    pair.Key,
                    s.SpeedOf(network.TrackRanks.GetValueOrDefault(pair.Key), network.Layout.LaneCount, drive.Direction),
                    ordered)
                {
                    Opens = network.Sections[first.Section].LaneStart(first.Lane) > 0,
                };
            });
        return new TrafficRoad(settings, network.Layout, 0, drive.Direction, 0) { Network = network, Tracks = tracks };
    }

    /// <summary>How many lanes a plain highway has.</summary>
    public int LaneCount => Layout.LaneCount;

    /// <summary>+1 when distances grow in the direction of travel, as path distances do; −1 when they shrink.</summary>
    public int Sign => Network is null ? Direction.Sign() : 1;

    /// <summary>Every track.</summary>
    public IEnumerable<int> TrackIds => Network is null ? Enumerable.Range(0, LaneCount) : Tracks.Keys;

    /// <summary>The speed of every car settled on <paramref name="track"/>.</summary>
    public float SpeedOf(int track) => Network is null
        ? Settings.SpeedOf(track, LaneCount, Direction)
        : Tracks.TryGetValue(track, out var t) ? t.Speed : Settings.Sanitized().LaneSpeeds[0];

    /// <summary>Where cars may be on <paramref name="track"/>, from and to, as distances in the direction they grow.</summary>
    public (double From, double To) Extent(int track)
    {
        if (Network is null)
            return (0, SpineLength);
        return Tracks.TryGetValue(track, out var t) ? (t.Segments[0].From, t.Segments[^1].To) : (0, -1);
    }

    /// <summary>Whether a car's middle at <paramref name="distance"/> is on <paramref name="track"/>, within <paramref name="slack"/>.</summary>
    public bool Holds(int track, double distance, double slack = 0)
    {
        var half = Settings.Sanitized().CarLength / 2;
        var (from, to) = Extent(track);
        return distance >= from + half - slack && distance <= to - half + slack;
    }

    /// <summary>
    /// Whether a formation car of <paramref name="track"/>, now at <paramref name="distance"/>, has only just come onto
    /// it, within the last <paramref name="travelled"/> metres, where its lane opens up beside the road. The car would
    /// appear there out of nowhere, in plain sight.
    /// </summary>
    public bool JustOpened(int track, double distance, double travelled) =>
        Network is not null && Tracks.TryGetValue(track, out var t) && t.Opens && !Holds(track, distance - Sign * travelled);

    /// <summary>The section and lane of <paramref name="track"/> at <paramref name="distance"/>, if it is there.</summary>
    public TrackSegment? SegmentAt(int track, double distance)
    {
        if (!Tracks.TryGetValue(track, out var t))
            return null;
        foreach (var segment in t.Segments)
        {
            if (distance <= segment.To)
                return segment;
        }

        return t.Segments[^1];
    }

    /// <summary>
    /// The track beside <paramref name="track"/> towards <paramref name="side"/> (+1 screen up, −1 screen down) that a
    /// car at <paramref name="distance"/> can change into: one whose lane runs beside it, in the same section, from
    /// <paramref name="distance"/> to <paramref name="until"/>.
    /// </summary>
    public int? Beside(int track, double distance, int side, double until)
    {
        if (Network is null)
        {
            var lane = track + side;
            return lane >= 0 && lane < LaneCount ? lane : null;
        }

        if (SegmentAt(track, distance) is not { } segment || !Network.Sections.TryGetValue(segment.Section, out var section))
            return null;
        var target = segment.Lane + side;
        if (target < 0 || target >= section.Lanes || until > segment.To || distance < segment.From)
            return null;
        if (distance < section.PathStart + section.LaneStart(target) + Settings.Sanitized().CarLength)
            return null;
        var other = section.TrackOf(target);
        return other >= 0 ? other : null;
    }

    /// <summary>
    /// The line between two lanes the bike rides, at <paramref name="offset"/> into <paramref name="section"/>, within
    /// <paramref name="margin"/>: on a plain highway the line's number, between lanes <c>i</c> and <c>i + 1</c>; on a
    /// road that splits, the track of the lane below it.
    /// </summary>
    public int? LineAt(int section, float offset, float margin)
    {
        if (Network is null)
            return LineWatch.LineAt(Layout, offset, margin);
        if (!Network.Sections.TryGetValue(section, out var s))
            return null;
        return LineWatch.LineAt(Layout with { LaneCount = s.Lanes }, offset, margin) is { } line ? s.TrackOf(line) : null;
    }

    /// <summary>The tracks either side of <paramref name="line"/> at <paramref name="distance"/>.</summary>
    public (int Low, int High)? LineTracks(int line, double distance)
    {
        if (Network is null)
            return line >= 0 && line + 1 < LaneCount ? (line, line + 1) : null;
        if (SegmentAt(line, distance) is not { } segment || !Network.Sections.TryGetValue(segment.Section, out var section))
            return null;
        var high = section.TrackOf(segment.Lane + 1);
        return high >= 0 ? (line, high) : null;
    }

    /// <summary>
    /// Where <paramref name="car"/> is on a road that splits: its section, how far into it, and how far to its side,
    /// easing across while it changes lane; and how fast it moves sideways, when a lane change takes
    /// <paramref name="laneChangeTime"/>. None on a plain highway, or off every track.
    /// </summary>
    public (RoutePoint Point, float LateralSpeed)? Place(TrafficCar car, float laneChangeTime)
    {
        if (Network is null || SegmentAt(car.Lane, car.Distance) is not { } segment
            || !Network.Sections.TryGetValue(segment.Section, out var section))
            return null;

        var to = section.LaneOffset(Layout, segment.Lane);
        var from = to;
        if (car.IsChanging && SegmentAt(car.FromLane, car.Distance) is { } old && old.Section == segment.Section)
            from = section.LaneOffset(Layout, old.Lane);
        var p = Math.Clamp(car.Progress, 0, 1);
        var offset = from + (to - from) * p * p * (3 - 2 * p);
        var lateral = car.IsChanging && laneChangeTime > 0 ? (to - from) * 6 * p * (1 - p) / laneChangeTime : 0;
        var t = (float)car.Distance - section.PathStart;
        return (new RoutePoint(section.Id, t, offset, (float)car.Distance), lateral);
    }
}

/// <summary>One lane of a track: the lane of a section, from and to which path distance the track runs on it.</summary>
public readonly record struct TrackSegment(int Section, int Lane, float From, float To);

/// <summary>A line of lanes, each carrying on into the next, and the speed its traffic keeps all along it.</summary>
public sealed record TrafficTrack(int Id, float Speed, ImmutableList<TrackSegment> Segments)
{
    /// <summary>
    /// Whether the track starts with a lane that opens up beside the road, where it widens. Its formation's cars never
    /// come onto the road there.
    /// </summary>
    public bool Opens { get; init; }
}

/// <summary>The cars on the road around the bike, at <paramref name="Time"/> seconds into the journey.</summary>
/// <param name="Time">How long ago the journey started, in seconds.</param>
/// <param name="Cars">Every car near the bike.</param>
/// <param name="Suppressed">
/// Formation cars near the bike that must not be spawned: their place was taken when they came near, they were on
/// the road already and left it, or they came onto a lane where it opens up. Without this, they would appear out of
/// nowhere in the middle of the screen.
/// </param>
/// <param name="Watch">How long the bike has been riding the line between two lanes, for setting traps.</param>
/// <param name="BikeDistance">Where along the spine the bike was.</param>
/// <param name="BikeSpeed">How fast the bike was going in the direction of travel, along the road.</param>
public sealed record TrafficState(
    double Time,
    ImmutableList<TrafficCar> Cars,
    ImmutableHashSet<TrafficCarId> Suppressed,
    LineWatch Watch,
    float BikeDistance,
    float BikeSpeed)
{
    /// <summary>No cars, before the journey starts.</summary>
    public static readonly TrafficState Empty =
        new(0, ImmutableList<TrafficCar>.Empty, ImmutableHashSet<TrafficCarId>.Empty, LineWatch.None, 0, 0);
}

/// <summary>
/// The traffic, moment by moment. Cars come onto the road from <see cref="TrafficPattern"/>'s formations at the edge of
/// the window around the bike, never where a lane opens up beside the road: a new lane fills with the cars that change
/// into it, and with those that come into the window from its edge. Once a car is on the road, the flow drives it. Every second each car rolls a
/// <see cref="TrafficSettings.LaneChangeChance"/> to move to a lane beside it (not while it is changing lane, nor in the
/// second it finishes), and does if that lane has
/// <see cref="HasRoom">room</see>. It moves over in <see cref="TrafficSettings.LaneChangeTime"/>, and blends its speed
/// into the new lane's on the way, so a lane still never runs into itself. Every roll is hashed from the seed, the car
/// and the second, so the same journey always gives the same traffic.
/// <para>
/// A bike that rides the line between two lanes, out of reach of either lane's cars, gets a trap: once it has been on
/// the line for its <see cref="LineWatch">delay</see>, the next car beside the line that would be level with the bike
/// halfway across, right on the line, changes lane across it, if it has room. The bike never counts for room.
/// </para>
/// </summary>
public static class TrafficFlow
{
    private const ulong DecisionPhaseSalt = 8;
    private const ulong DecisionSalt = 16;
    private const ulong SideSalt = 17;

    /// <summary>How far beyond the spawn window a car on the road may be before it is taken off.</summary>
    private const double Slack = 1;

    /// <summary>How much closer than the room it needs a car may be, to allow for rounding.</summary>
    private const double Tolerance = 0.01;

    /// <summary>The traffic as the journey starts, with the bike at <paramref name="bike"/>.</summary>
    public static TrafficState Start(TrafficRoad road, SpinePoint bike) =>
        Step(TrafficState.Empty with { BikeDistance = bike.Distance }, road, bike, 0);

    /// <summary>The traffic as the journey starts on a road that splits, with the bike at <paramref name="bike"/>.</summary>
    public static TrafficState Start(TrafficRoad road, RoutePoint bike) =>
        Step(TrafficState.Empty with { BikeDistance = bike.Path }, road, bike, 0);

    /// <summary>
    /// The traffic <paramref name="delta"/> seconds after <paramref name="state"/> on a road that splits, with the bike
    /// now at <paramref name="bike"/>. See <see cref="Step(TrafficState, TrafficRoad, SpinePoint, double)"/>.
    /// </summary>
    public static TrafficState Step(TrafficState state, TrafficRoad road, RoutePoint bike, double delta) =>
        Step(state, road, bike.Path, bike.Offset, bike.Section, delta);

    /// <summary>
    /// The traffic <paramref name="delta"/> seconds after <paramref name="state"/>, with the bike now at
    /// <paramref name="bike"/>. Each car moves along, carries on with or starts a lane change, and leaves the road once
    /// it is out of the window around the bike; formation cars that come into the window join it. A bike that has
    /// ridden a line too long gets a trap.
    /// </summary>
    public static TrafficState Step(TrafficState state, TrafficRoad road, SpinePoint bike, double delta) =>
        Step(state, road, bike.Distance, bike.Offset, -1, delta);

    private static TrafficState Step(
        TrafficState state, TrafficRoad road, float bikeDistance, float bikeOffset, int bikeSection, double delta)
    {
        var s = road.Settings.Sanitized();
        var sign = road.Sign;
        var dt = Math.Max(delta, 0);
        var time = state.Time + dt;

        var cars = state.Cars.Select(car => Advance(car, road, s, sign, dt)).ToList();

        // A car that was still changing lane rolls again only from the next second, so it settles in its new lane first.
        for (var i = 0; i < cars.Count; i++)
        {
            if (!state.Cars[i].IsChanging && Decide(cars, cars[i], road, s, state.Time, time) is { } target)
                cars[i] = cars[i] with { FromLane = cars[i].Lane, Lane = target, Progress = 0 };
        }

        var bikeSpeed = dt > 0 ? (float)(sign * (bikeDistance - state.BikeDistance) / dt) : state.BikeSpeed;
        var watch = LineWatch.Step(state.Watch, road.LineAt(bikeSection, bikeOffset, s.LineMargin), s, dt);
        if (watch.IsArmed && SetTrap(cars, watch.Line!.Value, road, s, sign, bikeDistance, bikeSpeed))
            watch = watch.Sprung(s);

        var formation = TrafficPattern.Around(road, bikeDistance, time);
        var inFormation = formation.Select(car => car.Id).ToHashSet();
        var suppressed = state.Suppressed.ToBuilder();

        double bikeAlong = sign * (bikeDistance - road.StartDistance);
        double from = bikeAlong - s.SpawnBehind - Slack, to = bikeAlong + s.SpawnAhead + Slack;
        cars.RemoveAll(car =>
        {
            var along = sign * (car.Distance - road.StartDistance);
            var gone = along < from || along > to || !road.Holds(car.Lane, car.Distance, Slack);
            if (gone && inFormation.Contains(car.Id))
                suppressed.Add(car.Id);
            return gone;
        });

        var live = cars.Select(car => car.Id).ToHashSet();
        foreach (var car in formation)
        {
            if (live.Contains(car.Id) || suppressed.Contains(car.Id))
                continue;
            // It stays left out for as long as it is near the bike, so it does not pop in further along the lane either.
            if (road.JustOpened(car.Lane, car.Distance, car.Speed * dt))
            {
                suppressed.Add(car.Id);
                continue;
            }

            if (HasRoom(cars, car, car.Lane, road))
                cars.Add(car);
            else
                suppressed.Add(car.Id);
        }

        suppressed.IntersectWith(inFormation);
        return new TrafficState(time, cars.ToImmutableList(), suppressed.ToImmutable(), watch, bikeDistance, bikeSpeed);
    }

    /// <summary>
    /// Sends a car across <paramref name="line"/> at the bike, if one will do: a car on either side of the line, not
    /// changing lane, that would be level with the bike while it covers the line (the middle of its change), and has
    /// room on the other side. Of those, the one nearest level with the bike goes. Whether one did.
    /// </summary>
    private static bool SetTrap(
        List<TrafficCar> cars, int line, TrafficRoad road, TrafficSettings s, int sign, float bikeDistance, float bikeSpeed)
    {
        int? best = null;
        int target = 0;
        var bestGap = double.MaxValue;
        if (road.LineTracks(line, bikeDistance) is not var (low, high))
            return false;
        for (var i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (car.IsChanging || (car.Lane != low && car.Lane != high))
                continue;
            var to = car.Lane == low ? high : low;
            var until = car.Distance + sign * (car.Speed * s.LaneChangeTime + s.CarLength);
            if (road.Network is not null && road.Beside(car.Lane, car.Distance, to == high ? 1 : -1, until) != to)
                continue;

            var gap = TrapGap(car, road.SpeedOf(to), s.LaneChangeTime, sign * (car.Distance - bikeDistance), bikeSpeed);
            if (gap > s.CarLength / 2 || gap >= bestGap || !HasRoom(cars, car, to, road))
                continue;
            (best, target, bestGap) = (i, to, gap);
        }

        if (best is not { } chosen)
            return false;
        cars[chosen] = cars[chosen] with { FromLane = cars[chosen].Lane, Lane = target, Progress = 0 };
        return true;
    }

    /// <summary>The share of a lane change, around its middle, during which the car covers the line it crosses.</summary>
    private static readonly double[] OnTheLine = [0.35, 0.5, 0.65];

    /// <summary>
    /// How close to level with the bike, along the road, a car <paramref name="ahead"/> of it would come while covering
    /// the line, if it started changing into a lane of <paramref name="targetSpeed"/> now and the bike kept its speed.
    /// </summary>
    private static double TrapGap(TrafficCar car, float targetSpeed, float laneChangeTime, double ahead, float bikeSpeed)
    {
        var closest = double.MaxValue;
        foreach (var share in OnTheLine)
        {
            // As in Advance, its speed blends evenly into the new lane's over the change.
            var t = share * laneChangeTime;
            var carGoes = car.Speed * t + (targetSpeed - car.Speed) * t * t / (2 * laneChangeTime);
            closest = Math.Min(closest, Math.Abs(ahead + carGoes - bikeSpeed * t));
        }

        return closest;
    }

    /// <summary>
    /// Whether <paramref name="car"/> has the room it needs, among <paramref name="cars"/>, to move into
    /// <paramref name="target"/> (or, when that is its own lane, to be there). The room it needs is a stretch of road
    /// from x1 to x2 around it, in the target lane and in its own: its own length, <see cref="TrafficSettings.MinGap"/>
    /// on either side, and, on the side it drifts towards, as far as it gains on or falls behind that lane's cars while
    /// it blends into the new lane's speed (and as far as a car still changing lane may yet drift itself). Nothing that
    /// takes up room in either lane may be in that stretch. Only cars count, never the bike.
    /// </summary>
    public static bool HasRoom(IEnumerable<TrafficCar> cars, TrafficCar car, int target, TrafficRoad road)
    {
        var s = road.Settings.Sanitized();
        var sign = road.Sign;
        // How far the car gets ahead of the target lane's cars over its change; its own lane's it falls behind as far.
        var gain = (road.SpeedOf(car.Lane) - road.SpeedOf(target)) * s.LaneChangeTime / 2.0;
        foreach (var other in cars)
        {
            if (other.Id == car.Id)
                continue;
            var inTarget = other.Occupies(target);
            var inOwn = target != car.Lane && other.Occupies(car.Lane);
            if (!inTarget && !inOwn)
                continue;

            var ahead = sign * (other.Distance - car.Distance);
            var towards = ahead >= 0 ? 1 : -1;
            var drift = Math.Max(inTarget ? towards * gain : 0, inOwn ? -towards * gain : 0);
            var theirs = Math.Abs(road.SpeedOf(other.Lane) - other.Speed) * s.LaneChangeTime / 2.0;
            var needed = s.CarLength + s.MinGap + Math.Max(drift, 0) + theirs;
            if (Math.Abs(ahead) < needed - Tolerance)
                return false;
        }

        return true;
    }

    /// <summary>The car <paramref name="dt"/> seconds on: further through its lane change, and further along the road.</summary>
    private static TrafficCar Advance(TrafficCar car, TrafficRoad road, TrafficSettings s, int sign, double dt)
    {
        var next = car;
        if (car.IsChanging)
        {
            var progress = MathF.Min(1, car.Progress + (float)(dt / s.LaneChangeTime));
            var fromSpeed = road.SpeedOf(car.FromLane);
            next = car with
            {
                Progress = progress,
                Speed = fromSpeed + (road.SpeedOf(car.Lane) - fromSpeed) * progress,
                FromLane = progress >= 1 ? car.Lane : car.FromLane,
            };
        }

        return next with { Distance = car.Distance + sign * (car.Speed + next.Speed) / 2.0 * dt };
    }

    /// <summary>
    /// The lane <paramref name="car"/> moves into, if its once-a-second roll between <paramref name="before"/> and
    /// <paramref name="after"/> comes up and a lane beside it has room: first the side the roll picked, then the other.
    /// </summary>
    private static int? Decide(
        IReadOnlyList<TrafficCar> cars, TrafficCar car, TrafficRoad road, TrafficSettings s, double before, double after)
    {
        if (s.LaneChangeChance <= 0)
            return null;

        // Each car rolls at its own moment within the second, so they do not all decide at once.
        var phase = TrafficPattern.Unit(s.Seed, car.Id.Lane, car.Id.Slot, DecisionPhaseSalt);
        var tick = Math.Floor(after + phase);
        if (tick <= Math.Floor(before + phase))
            return null;

        var roll = (ulong)tick * 2;
        if (TrafficPattern.Unit(s.Seed, car.Id.Lane, car.Id.Slot, DecisionSalt + roll) >= s.LaneChangeChance)
            return null;

        var side = TrafficPattern.Unit(s.Seed, car.Id.Lane, car.Id.Slot, SideSalt + roll) < 0.5 ? -1 : 1;
        var until = car.Distance + road.Sign * (car.Speed * s.LaneChangeTime + s.CarLength);
        foreach (var way in new[] { side, -side })
        {
            if (road.Beside(car.Lane, car.Distance, way, until) is { } target && HasRoom(cars, car, target, road))
                return target;
        }

        return null;
    }
}
