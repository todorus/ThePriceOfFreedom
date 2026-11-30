using System.Collections.Immutable;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class TrafficFlowTests
{
    private const int Lanes = 4;
    private const float Length = 8000;
    private const float Start = 20;
    private const double Dt = 1.0 / 60;
    private static readonly TrafficSettings Settings = new() { Seed = 3, Density = 0.6f, LaneChangeChance = 0.2f };
    private static readonly HighwayLayout Layout = new() { LaneCount = Lanes };

    /// <summary>The middle of lane 1, well away from any line.</summary>
    private static readonly float MidLane = Layout.LaneOffset(1);

    /// <summary>The line between lanes 1 and 2.</summary>
    private static readonly float OnLine = LineWatch.OffsetOf(Layout, 1);

    private static TrafficRoad Road(TrafficSettings? settings = null, TravelDirection direction = TravelDirection.Right) =>
        new(settings ?? Settings, Layout, Length, direction, direction.StartOn(Length, Start));

    /// <summary>
    /// The traffic at every tick of a drive with the bike at a steady <paramref name="bikeSpeed"/>, keeping to
    /// <paramref name="offset"/> (the middle of lane 1 unless told otherwise).
    /// </summary>
    private static IEnumerable<(float Bike, TrafficState State)> Drive(
        TrafficRoad road, double seconds, float bikeSpeed = 28, double dt = Dt, float? offset = null)
    {
        var sign = road.Direction.Sign();
        var side = offset ?? MidLane;
        var bike = road.StartDistance;
        var state = TrafficFlow.Start(road, new SpinePoint(bike, side));
        yield return (bike, state);
        for (var t = 0; t < (int)Math.Round(seconds / dt); t++)
        {
            bike += sign * bikeSpeed * (float)dt;
            state = TrafficFlow.Step(state, road, new SpinePoint(bike, side), dt);
            yield return (bike, state);
        }
    }

    /// <summary>Every lane change in a drive: when it started, the car as it started, and the bike's distance then.</summary>
    private static List<(double Time, TrafficCar Car, float Bike)> Changes(IEnumerable<(float Bike, TrafficState State)> drive)
    {
        var changes = new List<(double, TrafficCar, float)>();
        foreach (var (bike, state) in drive)
            changes.AddRange(state.Cars.Where(car => car.IsChanging && car.Progress == 0).Select(car => (state.Time, car, bike)));
        return changes;
    }

    private static TrafficCar Car(int lane, double distance, float speed, long slot = 0) =>
        new(new TrafficCarId(lane, slot), lane, distance, speed);

    [Fact]
    public void The_same_drive_gives_the_same_traffic()
    {
        var once = Drive(Road(), 30).Last().State.Cars;
        var again = Drive(Road(), 30).Last().State.Cars;

        Assert.Equal(once, again);
    }

    [Fact]
    public void Another_seed_changes_lanes_differently()
    {
        var once = Drive(Road(), 30).Last().State.Cars;
        var other = Drive(Road(Settings with { Seed = 4 }), 30).Last().State.Cars;

        Assert.NotEqual(once, other);
    }

    [Fact]
    public void The_traffic_starts_as_the_formations()
    {
        var road = Road();
        var state = TrafficFlow.Start(road, new SpinePoint(road.StartDistance, MidLane));
        var formation = TrafficPattern.Around(Settings, Lanes, Length, road.Direction, road.StartDistance, road.StartDistance, 0);

        Assert.NotEmpty(state.Cars);
        Assert.Equal(formation, state.Cars);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Without_lane_changes_the_traffic_keeps_to_its_formations(TravelDirection direction)
    {
        var road = Road(Settings with { LaneChangeChance = 0 }, direction);

        foreach (var (bike, state) in Drive(road, 20).Where((_, i) => i % 30 == 0))
        {
            var formation = TrafficPattern.Around(
                road.Settings, Lanes, Length, direction, road.StartDistance, bike, state.Time).ToDictionary(car => car.Id);
            var live = state.Cars.Select(car => car.Id).ToHashSet();
            Assert.Subset(live, formation.Keys.ToHashSet());
            // A car leaving the window stays on the road a metre longer than its formation does.
            Assert.All(state.Cars.Where(car => !formation.ContainsKey(car.Id)), car =>
            {
                var ahead = direction.Sign() * (car.Distance - bike);
                Assert.True(ahead > road.Settings.SpawnAhead - 0.1 || ahead < -road.Settings.SpawnBehind + 0.1);
            });
            Assert.All(state.Cars.Where(car => formation.ContainsKey(car.Id)), car =>
            {
                Assert.Equal(formation[car.Id].Lane, car.Lane);
                Assert.Equal(formation[car.Id].Distance, car.Distance, 0.01);
            });
        }
    }

    [Fact]
    public void Cars_change_lanes_but_never_off_the_road()
    {
        var road = Road(Settings with { LaneChangeChance = 1 });
        var states = Drive(road, 30).Select(step => step.State).ToList();

        Assert.Contains(states, state => state.Cars.Any(car => car.IsChanging));
        Assert.Contains(states.Last().Cars, car => car.Lane != car.Id.Lane);
        Assert.All(states.SelectMany(state => state.Cars), car =>
        {
            Assert.InRange(car.Lane, 0, Lanes - 1);
            Assert.InRange(car.FromLane, 0, Lanes - 1);
            Assert.True(Math.Abs(car.Lane - car.FromLane) <= 1);
        });
    }

    [Fact]
    public void A_lane_change_takes_its_time_and_ends_at_the_new_lanes_speed()
    {
        var road = Road();
        var layout = new HighwayLayout();
        var history = Drive(road, 60).Select(step => step.State).ToList();

        var (startedAt, id) = history
            .SelectMany((state, i) => state.Cars.Where(car => car.IsChanging && car.Progress == 0).Select(car => (i, car.Id)))
            .First(change => change.i + (int)(Settings.LaneChangeTime / Dt) + 2 < history.Count);
        var track = history.Skip(startedAt).TakeWhile(state => state.Cars.Any(car => car.Id == id))
            .Select(state => state.Cars.Single(car => car.Id == id)).ToList();
        var changing = track.TakeWhile(car => car.IsChanging).ToList();
        var target = track[0].Lane;

        Assert.InRange(changing.Count * Dt, Settings.LaneChangeTime - 2 * Dt, Settings.LaneChangeTime + 2 * Dt);
        var offsets = changing.Select(car => car.Offset(layout)).ToList();
        var up = layout.LaneOffset(target) > layout.LaneOffset(track[0].FromLane);
        for (var i = 1; i < offsets.Count; i++)
            Assert.True(up ? offsets[i] >= offsets[i - 1] : offsets[i] <= offsets[i - 1]);
        var settled = track[changing.Count];
        Assert.Equal(target, settled.Lane);
        Assert.Equal(target, settled.FromLane);
        Assert.Equal(layout.LaneOffset(target), settled.Offset(layout), 0.001);
        Assert.Equal(road.SpeedOf(target), settled.Speed, 0.001);
    }

    [Fact]
    public void A_car_has_no_room_when_another_is_in_the_stretch_it_needs()
    {
        var road = Road(Settings with { LaneSpeeds = [25f, 25f, 25f, 25f] });
        var car = Car(1, 1000, 25, slot: 1);
        var needed = Settings.CarLength + Settings.MinGap;

        Assert.False(TrafficFlow.HasRoom([car, Car(2, 1000 + needed - 0.5, 25)], car, 2, road));
        Assert.False(TrafficFlow.HasRoom([car, Car(2, 1000 - needed + 0.5, 25)], car, 2, road));
        Assert.True(TrafficFlow.HasRoom([car, Car(2, 1000 + needed + 0.5, 25)], car, 2, road));
        Assert.True(TrafficFlow.HasRoom([car, Car(3, 1000, 25)], car, 2, road));
        Assert.True(TrafficFlow.HasRoom([car], car, 2, road));
    }

    [Fact]
    public void The_room_a_car_needs_grows_with_the_speed_it_has_to_match()
    {
        var road = Road(Settings with { LaneSpeeds = [20f, 30f, 30f, 30f] });
        var car = Car(1, 1000, 30, slot: 1);
        var margin = 10 * Settings.LaneChangeTime / 2;
        var needed = Settings.CarLength + Settings.MinGap;

        Assert.False(TrafficFlow.HasRoom([car, Car(0, 1000 + needed + margin - 0.5, 20)], car, 0, road));
        Assert.True(TrafficFlow.HasRoom([car, Car(0, 1000 + needed + margin + 0.5, 20)], car, 0, road));
        // Slowing into the slow lane, it falls back from its own lane's cars and gains on the slow lane's: only the
        // side it drifts towards needs the extra room.
        Assert.True(TrafficFlow.HasRoom([car, Car(0, 1000 - needed - 0.5, 20)], car, 0, road));
        Assert.False(TrafficFlow.HasRoom([car, Car(1, 1000 - needed - 0.5, 30)], car, 0, road));
        Assert.True(TrafficFlow.HasRoom([car, Car(1, 1000 + needed + 0.5, 30)], car, 0, road));
    }

    [Fact]
    public void A_car_changing_lane_takes_up_room_in_both()
    {
        var road = Road(Settings with { LaneSpeeds = [25f, 25f, 25f, 25f] });
        var car = Car(0, 1000, 25, slot: 1);
        var changing = Car(2, 1000, 25) with { FromLane = 1, Progress = 0.5f };

        Assert.False(TrafficFlow.HasRoom([car, changing], car, 1, road));
    }

    [Fact]
    public void The_bike_never_counts_as_taking_up_room()
    {
        // HasRoom only ever looks at cars: there is nothing to pass for the bike.
        var road = Road();
        var car = Car(1, 1000, 25);

        Assert.True(TrafficFlow.HasRoom(ImmutableList<TrafficCar>.Empty, car, 2, road));
    }

    [Theory]
    [InlineData(TravelDirection.Right, 28f)]
    [InlineData(TravelDirection.Left, 28f)]
    [InlineData(TravelDirection.Right, 60f)]
    [InlineData(TravelDirection.Right, 5f)]
    public void Cars_sharing_a_lane_never_run_into_each_other(TravelDirection direction, float bikeSpeed)
    {
        var road = Road(Settings with { Density = 0.8f, LaneChangeChance = 0.3f }, direction);

        foreach (var (_, state) in Drive(road, 120, bikeSpeed))
        {
            for (var lane = 0; lane < Lanes; lane++)
            {
                var distances = state.Cars.Where(car => car.Occupies(lane)).Select(car => car.Distance).Order().ToList();
                for (var i = 1; i < distances.Count; i++)
                    Assert.True(distances[i] - distances[i - 1] >= Settings.CarLength,
                        $"Two cars in lane {lane} at {state.Time:F2}s: {distances[i - 1]:F2} and {distances[i]:F2}");
            }
        }
    }

    [Theory]
    [InlineData(28f)]
    [InlineData(60f)]
    [InlineData(5f)]
    public void Cars_only_come_onto_the_road_at_the_edges_of_the_window(float bikeSpeed)
    {
        var road = Road(Settings with { LaneChangeChance = 0.3f });
        var steps = Drive(road, 60, bikeSpeed).ToList();
        var edge = Settings.LaneSpeeds.Max() + bikeSpeed;

        for (var i = 1; i < steps.Count; i++)
        {
            var before = steps[i - 1].State.Cars.Select(car => car.Id).ToHashSet();
            var bike = steps[i].Bike;
            Assert.All(steps[i].State.Cars.Where(car => !before.Contains(car.Id)), car =>
            {
                var ahead = car.Distance - bike;
                var margin = edge * Dt + 0.1;
                var atEdge = ahead >= Settings.SpawnAhead - margin || ahead <= -Settings.SpawnBehind + margin;
                // Cars also drive onto the highway at its start, behind the wall across its end.
                var atStart = car.Distance <= Settings.CarLength / 2 + margin;
                Assert.True(atEdge || atStart, $"{car.Id} appeared {ahead:F2} m from the bike at {steps[i].State.Time:F2}s");
            });
        }
    }

    [Fact]
    public void Cars_stay_in_the_window_around_the_bike()
    {
        var road = Road();

        foreach (var (bike, state) in Drive(road, 60))
            Assert.All(state.Cars, car => Assert.InRange(car.Distance - bike, -Settings.SpawnBehind - 1.01, Settings.SpawnAhead + 1.01));
    }

    [Fact]
    public void Without_traffic_there_are_no_cars()
    {
        Assert.All(Drive(Road(Settings with { Density = 0 }), 10), step => Assert.Empty(step.State.Cars));
    }

    [Fact]
    public void A_bike_in_the_middle_of_a_lane_sets_no_trap()
    {
        var road = Road(Settings with { Density = 0.5f, LaneChangeChance = 0 });

        Assert.Empty(Changes(Drive(road, 60, bikeSpeed: 40)));
    }

    [Theory]
    [InlineData(TravelDirection.Right, 40f)]
    [InlineData(TravelDirection.Left, 40f)]
    [InlineData(TravelDirection.Right, 15f)]
    public void Riding_the_line_sets_a_trap_across_it_once_its_delay_has_passed(TravelDirection direction, float bikeSpeed)
    {
        var road = Road(Settings with { Density = 0.5f, LaneChangeChance = 0 }, direction);

        var first = Changes(Drive(road, 30, bikeSpeed, offset: OnLine)).First();

        Assert.InRange(first.Time, Settings.TrapDelayMin, Settings.TrapDelayMax + 5);
        Assert.Equal([1, 2], new[] { first.Car.FromLane, first.Car.Lane }.Order());
    }

    [Theory]
    [InlineData(TravelDirection.Right, 40f)]
    [InlineData(TravelDirection.Left, 40f)]
    [InlineData(TravelDirection.Right, 15f)]
    [InlineData(TravelDirection.Right, 27f)] // between the two lanes' speeds: cars come level with the bike only slowly
    [InlineData(TravelDirection.Right, 60f)]
    public void The_trap_car_is_level_with_the_bike_when_it_is_on_the_line(TravelDirection direction, float bikeSpeed)
    {
        var road = Road(Settings with { Density = 0.5f, LaneChangeChance = 0 }, direction);
        var steps = Drive(road, 60, bikeSpeed, offset: OnLine).ToList();
        var trap = Changes(steps).First();

        var onTheLine = steps
            .Where(step => step.State.Time > trap.Time)
            .TakeWhile(step => step.State.Cars.Any(car => car.Id == trap.Car.Id))
            .Select(step => (step.Bike, Car: step.State.Cars.Single(car => car.Id == trap.Car.Id)))
            .Where(step => step.Car.Progress is >= 0.35f and <= 0.65f)
            .ToList();

        Assert.NotEmpty(onTheLine);
        Assert.All(onTheLine, step => Assert.InRange(step.Car.Offset(Layout), OnLine - 1.1, OnLine + 1.1));
        var closest = onTheLine.Min(step => Math.Abs(step.Car.Distance - step.Bike));
        Assert.True(closest <= Settings.CarLength / 2 + 0.1, $"The trap car came no closer than {closest:F2} m");
    }

    [Fact]
    public void Staying_on_the_line_sets_trap_after_trap()
    {
        var road = Road(Settings with { Density = 0.5f, LaneChangeChance = 0 });

        var times = Changes(Drive(road, 60, bikeSpeed: 40, offset: OnLine)).Select(change => change.Time).ToList();

        Assert.True(times.Count >= 4, $"Only {times.Count} traps in a minute on the line");
        for (var i = 1; i < times.Count; i++)
            Assert.True(times[i] - times[i - 1] >= Settings.TrapDelayMin - Dt, $"Traps at {times[i - 1]:F2}s and {times[i]:F2}s");
    }

    [Theory]
    [InlineData(TravelDirection.Right, 27f)]
    [InlineData(TravelDirection.Left, 33f)]
    [InlineData(TravelDirection.Right, 45f)]
    public void Traps_never_make_cars_run_into_each_other(TravelDirection direction, float bikeSpeed)
    {
        var road = Road(Settings with { Density = 0.8f, LaneChangeChance = 0.3f, TrapDelayMin = 0.5f, TrapDelayMax = 1 }, direction);

        foreach (var (_, state) in Drive(road, 120, bikeSpeed, offset: OnLine))
        {
            for (var lane = 0; lane < Lanes; lane++)
            {
                var distances = state.Cars.Where(car => car.Occupies(lane)).Select(car => car.Distance).Order().ToList();
                for (var i = 1; i < distances.Count; i++)
                    Assert.True(distances[i] - distances[i - 1] >= Settings.CarLength,
                        $"Two cars in lane {lane} at {state.Time:F2}s: {distances[i - 1]:F2} and {distances[i]:F2}");
            }
        }
    }
}
