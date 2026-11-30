using System.Numerics;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Domain.Tests.trailer.models;

public sealed class ShotTrafficTests
{
    private static readonly Vector2 CarSize = new(2, 4.5f);
    private static readonly TrafficSettings Traffic = new() { CarWidth = 2, CarLength = 4.5f };

    private static ShotDrive Road() =>
        ShotRoad.Drive(DrivingSettings.Default, new ShotRoadSettings { Bend = u => 25 * u });

    [Fact]
    public void The_games_traffic_fills_the_lanes_around_the_hero_point()
    {
        var road = Road();
        var settings = new ShotTrafficSettings { Behind = 100, Ahead = 200 };

        var cars = ShotTraffic.Formation(road, Traffic, settings);

        Assert.NotEmpty(cars);
        foreach (var car in cars)
        {
            var at = road.Drive.Network.Locate(car.Position);
            Assert.InRange(at.T - road.HeroT, -100.5f, 200.5f);
            Assert.NotNull(car.PaletteKey);
            Assert.Null(car.Manual);
        }
    }

    [Fact]
    public void Another_moment_gives_another_formation()
    {
        var road = Road();

        var early = ShotTraffic.Formation(road, Traffic, new ShotTrafficSettings { Time = 10 });
        var late = ShotTraffic.Formation(road, Traffic, new ShotTrafficSettings { Time = 13 });

        Assert.NotEqual(early.Select(car => car.Position), late.Select(car => car.Position));
    }

    [Fact]
    public void Cars_in_the_bikes_way_are_left_out_and_the_rest_stay()
    {
        var road = Road();
        var settings = new ShotTrafficSettings { Clearance = 1.5f };
        var formation = ShotTraffic.Formation(road, Traffic, settings);
        // A ride along the middle of every lane, long enough to meet some cars.
        var ride = Enumerable.Range(0, 4)
            .SelectMany(lane => ShotRide.Poses(road, new ShotRideSettings { Lane = lane, Length = 150 }, 0.05f))
            .ToList();

        var cleared = ShotTraffic.Clear(formation, ride, settings.Clearance, CarSize);

        Assert.True(cleared.Count < formation.Count);
        Assert.All(cleared, car => Assert.All(ride, pose =>
            Assert.True(ShotTraffic.Distance(car, pose.Position, CarSize) >= settings.Clearance)));
        Assert.All(formation.Except(cleared), car =>
            Assert.Contains(ride, pose => ShotTraffic.Distance(car, pose.Position, CarSize) < settings.Clearance));
    }

    [Fact]
    public void Cars_placed_by_hand_stand_in_their_lane_relative_to_the_hero_point()
    {
        var road = Road();
        var spec = new ShotCarSpec(Lane: 3, Along: 12, Nudge: 0.5f, Yaw: 0);

        var car = ShotTraffic.Placed(road, [spec]).Single();

        var at = road.Drive.Network.Locate(car.Position);
        Assert.Equal(road.HeroT + 12, at.T, 0.05f);
        Assert.Equal(road.Section.LaneOffset(road.Drive.Layout, 3) + 0.5f, at.Offset, 0.05f);
        Assert.Equal(0, car.Manual);
        Assert.Null(car.PaletteKey);
        Assert.True(Vector2.Dot(car.Forward, road.Frame.Forward(at.T)) > 0.9999f);
    }

    [Fact]
    public void A_yaw_turns_a_placed_car_to_the_riders_left()
    {
        var road = Road();

        var car = ShotTraffic.Placed(road, [new ShotCarSpec(1, 0, 0, 10)]).Single();

        var forward = road.Frame.Forward(road.HeroT);
        var left = road.Frame.Normal(road.HeroT);
        Assert.Equal(MathF.Cos(10 * MathF.PI / 180), Vector2.Dot(car.Forward, forward), 0.001f);
        Assert.True(Vector2.Dot(car.Forward, left) > 0.17f);
    }

    [Fact]
    public void Cars_placed_by_hand_are_never_cleared()
    {
        var road = Road();
        var settings = new ShotTrafficSettings { Fill = false, Cars = [new ShotCarSpec(1, 0, 0, 0)] };
        var ride = ShotRide.Poses(road, new ShotRideSettings { Lane = 1 }, 0.05f);

        var cars = ShotTraffic.Place(road, Traffic, settings, ride, CarSize);

        Assert.Single(cars);
    }

    [Fact]
    public void The_colour_is_picked_as_the_games_spawner_picks_it()
    {
        var id = new TrafficCarId(Lane: 2, Slot: 37);

        Assert.Equal((ulong)(37L * 7919 + 2 * 104729), ShotTraffic.PaletteKey(id));
    }

    [Fact]
    public void A_point_inside_a_car_is_no_distance_from_it()
    {
        var car = new ShotCar(new Vector2(10, 0), Vector2.UnitX, null, 0);

        Assert.Equal(0, ShotTraffic.Distance(car, new Vector2(11, 0.5f), CarSize));
        Assert.Equal(1, ShotTraffic.Distance(car, new Vector2(10, 2), CarSize), 0.0001f);
        Assert.Equal(0.75f, ShotTraffic.Distance(car, new Vector2(13, 0), CarSize), 0.0001f);
    }

    [Fact]
    public void Each_car_of_the_games_traffic_is_the_type_the_game_picks()
    {
        var road = Road();
        var traffic = Traffic with { Seed = 77 };
        var mix = new TrafficCarMix([0.7f, 1f, 0.7f]);
        var settings = new ShotTrafficSettings();

        var typed = ShotTraffic.Formation(road, traffic, settings, mix);
        var ids = TrafficPattern.Around(
            TrafficRoad.On(traffic with { SpawnBehind = settings.Behind, SpawnAhead = settings.Ahead }, road.Drive),
            road.Section.PathStart + road.HeroT, settings.Time);

        Assert.Equal(ids.Count, typed.Count);
        Assert.Equal(ids.Select(car => mix.Pick(car.Id, 77) ?? 0), typed.Select(car => car.Type));
        Assert.True(typed.Select(car => car.Type).Distinct().Count() > 1, "a mix of three types gives more than one");
    }

    [Fact]
    public void Without_a_mix_every_car_is_the_first_type()
    {
        var cars = ShotTraffic.Formation(Road(), Traffic, new ShotTrafficSettings(), new TrafficCarMix([]));

        Assert.All(cars, car => Assert.Equal(0, car.Type));
    }

    [Fact]
    public void A_car_placed_by_hand_keeps_its_type()
    {
        var road = Road();

        var cars = ShotTraffic.Placed(road, [new ShotCarSpec(1, 5, 0, 0, Type: 2), new ShotCarSpec(2, 5, 0, 0, Type: -3)]);

        Assert.Equal([2, 0], cars.Select(car => car.Type));
    }
}
