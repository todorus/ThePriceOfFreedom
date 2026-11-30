using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class TrafficNetworkTests
{
    private const double Dt = 1.0 / 30;
    private static readonly TrafficSettings Traffic = new() { Seed = 5, Density = 0.7f, LaneChangeChance = 0.3f };

    private static Drive Drive(JoinKind join, TravelDirection direction = TravelDirection.Right)
    {
        var settings = DrivingSettings.Default with
        {
            Junction = new JunctionSettings { MergeChance = join == JoinKind.Merge ? 1 : 0 },
        };
        var plan = RoutePlan.Create(4000, 1000, settings.Junction.MinGap, [new(1200, ForkSide.Far), new(2600, ForkSide.Near)]);
        var drive = InteractiveFiction.Driving.Models.Drive.Generate(settings, direction, plan);
        return drive.Take(ForkSide.Far)!.Value.Drive;
    }

    /// <summary>The sections the bike rides through, in order, taking the forks that were taken.</summary>
    private static List<RoadSection> Ridden(RouteNetwork network)
    {
        var ridden = new List<RoadSection> { network.First };
        while (true)
        {
            var last = ridden[^1];
            int? next = network.ForkAfter(last.Id) is { Taken: { } side } fork
                ? fork.Branch(side).Section
                : network.After(last.Id).Where(id => network.Sections[id].Role == SectionRole.Trunk).Cast<int?>().FirstOrDefault();
            if (next is not { } id)
                return ridden;
            ridden.Add(network.Sections[id]);
        }
    }

    private static RoutePoint BikeAt(RouteNetwork network, List<RoadSection> ridden, float path, int lane)
    {
        var section = ridden.FirstOrDefault(s => path < s.PathEnd) ?? ridden[^1];
        var t = Math.Clamp(path - section.PathStart, 0, section.Length);
        return network.At(section.Id, t, section.LaneOffset(network.Layout, Math.Min(lane, section.Lanes - 1)));
    }

    private static IEnumerable<(float Path, TrafficState State)> Ride(TrafficRoad road, Drive drive, float from, float to, float speed = 40)
    {
        var ridden = Ridden(drive.Network);
        var path = from;
        var state = TrafficFlow.Start(road, BikeAt(drive.Network, ridden, path, 1));
        yield return (path, state);
        while (path < to)
        {
            path += speed * (float)Dt;
            state = TrafficFlow.Step(state, road, BikeAt(drive.Network, ridden, path, 1), Dt);
            yield return (path, state);
        }
    }

    [Fact]
    public void Every_lane_of_the_road_is_on_a_track_whose_lanes_follow_on_from_one_another()
    {
        var drive = Drive(JoinKind.Merge);
        var road = TrafficRoad.On(Traffic, drive);

        Assert.All(drive.Network.Sections.Values, section =>
            Assert.All(Enumerable.Range(0, section.Lanes), lane => Assert.True(road.Tracks.ContainsKey(section.TrackOf(lane)))));
        Assert.All(road.Tracks.Values, track =>
        {
            foreach (var (a, b) in track.Segments.Zip(track.Segments.Skip(1)))
            {
                Assert.Equal(a.To, b.From, 0.5f);
                Assert.Contains(drive.Network.Links, link =>
                    link.FromSection == a.Section && link.FromLane == a.Lane && link.ToSection == b.Section && link.ToLane == b.Lane);
            }
        });
    }

    [Fact]
    public void A_road_that_never_splits_has_its_lanes_as_tracks_at_their_own_speeds()
    {
        var drive = InteractiveFiction.Driving.Models.Drive.Generate(
            DrivingSettings.Default, TravelDirection.Right, RoutePlan.Straight(3000));

        var road = TrafficRoad.On(Traffic, drive);

        Assert.Equal([0, 1, 2, 3], road.Tracks.Keys);
        Assert.Equal(Traffic.LaneSpeeds, road.Tracks.Values.Select(track => track.Speed));
    }

    [Fact]
    public void A_branch_keeps_the_speeds_of_the_lanes_it_split_off_from()
    {
        var drive = Drive(JoinKind.Widen);
        var road = TrafficRoad.On(Traffic, drive);
        var fork = drive.Network.Forks.Values.First();
        var parent = drive.Network.Sections[fork.Parent];
        var far = drive.Network.Sections[fork.Far.Section];

        Assert.Equal(parent.TrackOf(2), far.TrackOf(0));
        Assert.Equal(parent.TrackOf(3), far.TrackOf(1));
        Assert.Equal(road.SpeedOf(parent.TrackOf(3)), road.SpeedOf(far.TrackOf(1)));
    }

    [Theory]
    [InlineData(JoinKind.Widen)]
    [InlineData(JoinKind.Merge)]
    public void Cars_follow_their_tracks_through_the_split_and_the_join_and_only_change_lane_beside_one_another(JoinKind join)
    {
        var drive = Drive(join);
        var road = TrafficRoad.On(Traffic, drive);
        var changes = 0;

        foreach (var (_, state) in Ride(road, drive, 900, 1900))
        {
            foreach (var car in state.Cars)
            {
                Assert.True(road.Holds(car.Lane, car.Distance, 1.5), $"{car} is off its track");
                Assert.NotNull(road.Place(car, Traffic.LaneChangeTime));
                if (!car.IsChanging || car.Progress > 0)
                    continue;

                // A lane change starts beside the lane it leaves, and both run side by side until it is done.
                changes++;
                var from = road.SegmentAt(car.FromLane, car.Distance)!.Value;
                var to = road.SegmentAt(car.Lane, car.Distance)!.Value;
                Assert.Equal(from.Section, to.Section);
                Assert.Equal(1, Math.Abs(from.Lane - to.Lane));
                var done = car.Distance + car.Speed * Traffic.LaneChangeTime;
                Assert.Equal(from.Section, road.SegmentAt(car.FromLane, done)!.Value.Section);
            }
        }

        Assert.True(changes > 0, "some cars change lane");
    }

    [Fact]
    public void Cars_on_the_road_that_merges_in_carry_on_onto_the_highway()
    {
        var drive = Drive(JoinKind.Merge);
        var road = TrafficRoad.On(Traffic, drive);
        var fork = drive.Network.Forks.Values.First();
        var feeder = drive.Network.Sections[fork.Far.Feeder!.Value];
        var feederTracks = Enumerable.Range(0, feeder.Lanes).Select(feeder.TrackOf).ToHashSet();
        var join = drive.Network.Sections[fork.Far.Section].PathEnd;

        var merged = Ride(road, drive, 900, 2000)
            .SelectMany(step => step.State.Cars)
            .Any(car => feederTracks.Contains(car.Id.Lane) && car.Distance > join + 20);

        Assert.True(merged, "a car from the road merging in drives on past the join");
    }

    [Fact]
    public void A_new_lane_only_takes_cars_once_it_has_opened()
    {
        var drive = Drive(JoinKind.Widen);
        var road = TrafficRoad.On(Traffic, drive);
        var fork = drive.Network.Forks.Values.First();
        var trunk = drive.Network.Sections[drive.Network.After(fork.Far.Section).Single()];
        var opened = Enumerable.Range(0, trunk.Lanes).Where(lane => trunk.LaneStart(lane) > 0).ToList();

        Assert.NotEmpty(opened);
        foreach (var (_, state) in Ride(road, drive, 900, 1900))
        foreach (var car in state.Cars.Where(car => opened.Select(trunk.TrackOf).Contains(car.Lane)))
            Assert.True(car.Distance >= trunk.PathStart + trunk.LaneStart(opened[0]), $"{car} is in a lane before it opens");
    }

    /// <summary>The tracks of the lanes that open up where the branch the bike took widens.</summary>
    private static HashSet<int> OpenedTracks(Drive drive)
    {
        var fork = drive.Network.Forks.Values.First();
        var trunk = drive.Network.Sections[drive.Network.After(fork.Far.Section).Single()];
        return Enumerable.Range(0, trunk.Lanes).Where(lane => trunk.LaneStart(lane) > 0).Select(trunk.TrackOf).ToHashSet();
    }

    [Theory]
    [InlineData(40f)]
    [InlineData(5f)]
    public void Cars_never_come_onto_a_new_lane_where_it_opens(float speed)
    {
        var drive = Drive(JoinKind.Widen);
        var road = TrafficRoad.On(Traffic, drive);
        var opened = OpenedTracks(drive);
        var steps = Ride(road, drive, 1200, 1900, speed).ToList();
        var margin = (Traffic.LaneSpeeds.Max() + speed) * Dt + 0.1;

        Assert.NotEmpty(opened);
        for (var i = 1; i < steps.Count; i++)
        {
            var before = steps[i - 1].State.Cars.Select(car => car.Id).ToHashSet();
            var (bike, state) = steps[i];
            foreach (var car in state.Cars.Where(car => opened.Contains(car.Id.Lane) && !before.Contains(car.Id)))
            {
                var ahead = car.Distance - bike;
                var atEdge = ahead >= Traffic.SpawnAhead - margin || ahead <= -Traffic.SpawnBehind + margin;
                Assert.True(atEdge, $"{car.Id} came onto a new lane {ahead:F2} m from the bike at {state.Time:F2}s");
            }
        }
    }

    [Fact]
    public void New_lanes_still_get_traffic()
    {
        var drive = Drive(JoinKind.Widen);
        var road = TrafficRoad.On(Traffic, drive);
        var opened = OpenedTracks(drive);

        var used = Ride(road, drive, 1200, 2200).SelectMany(step => step.State.Cars).Any(car => opened.Contains(car.Lane));

        Assert.True(used, "cars drive on the lanes that opened up");
    }

    [Fact]
    public void The_same_drive_gives_the_same_traffic()
    {
        var drive = Drive(JoinKind.Merge);
        var road = TrafficRoad.On(Traffic, drive);

        var once = Ride(road, drive, 900, 1500).Last().State.Cars;
        var again = Ride(road, drive, 900, 1500).Last().State.Cars;

        Assert.Equal(once, again);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void A_car_is_placed_in_its_lane_on_its_section(TravelDirection direction)
    {
        var drive = Drive(JoinKind.Merge, direction);
        var road = TrafficRoad.On(Traffic, drive);
        var state = Ride(road, drive, 1100, 1300).Last().State;

        Assert.NotEmpty(state.Cars);
        foreach (var car in state.Cars.Where(car => !car.IsChanging))
        {
            var (point, lateral) = road.Place(car, Traffic.LaneChangeTime)!.Value;
            var section = drive.Network.Sections[point.Section];
            var segment = road.SegmentAt(car.Lane, car.Distance)!.Value;
            Assert.Equal(section.LaneOffset(drive.Layout, segment.Lane), point.Offset, 0.01f);
            Assert.Equal(car.Distance, point.Path, 0.01f);
            Assert.Equal(0, lateral);
        }
    }
}
