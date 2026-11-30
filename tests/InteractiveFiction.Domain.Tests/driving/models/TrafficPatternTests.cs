using System.Collections.Immutable;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class TrafficPatternTests
{
    private const int Lanes = 4;
    private const float Length = 5000;
    private static readonly TrafficSettings Settings = new() { Seed = 3, Density = 0.6f };

    private static ImmutableList<TrafficCar> Around(
        float bike, double time, TravelDirection direction = TravelDirection.Right, float start = 20, TrafficSettings? settings = null) =>
        TrafficPattern.Around(settings ?? Settings, Lanes, Length, direction, start, bike, time);

    [Fact]
    public void The_same_moment_gives_the_same_cars()
    {
        Assert.Equal(Around(400, 12.5), Around(400, 12.5));
    }

    [Fact]
    public void Another_seed_gives_another_formation()
    {
        Assert.NotEqual(Around(400, 12.5), Around(400, 12.5, settings: Settings with { Seed = 4 }));
    }

    [Fact]
    public void There_is_traffic_in_every_lane()
    {
        var lanes = Around(1000, 30).Select(car => car.Lane).Distinct().Order();

        Assert.Equal(Enumerable.Range(0, Lanes), lanes);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Cars_only_exist_in_the_window_around_the_bike(TravelDirection direction)
    {
        var sign = direction.Sign();
        const float bike = 2500;
        var cars = Around(bike, 40, direction, direction.StartOn(Length, 20));

        Assert.NotEmpty(cars);
        Assert.All(cars, car =>
        {
            var ahead = sign * (car.Distance - bike);
            Assert.InRange(ahead, -Settings.SpawnBehind - 0.01f, Settings.SpawnAhead + 0.01f);
        });
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Every_car_drives_at_its_lanes_speed_in_the_direction_of_travel(TravelDirection direction)
    {
        const float bike = 2500;
        const double dt = 0.5;
        var start = direction.StartOn(Length, 20);
        var before = Around(bike, 50, direction, start).ToDictionary(car => car.Id);
        var after = Around(bike, 50 + dt, direction, start);

        var moved = after.Where(car => before.ContainsKey(car.Id)).ToList();
        Assert.NotEmpty(moved);
        Assert.All(moved, car =>
        {
            var expected = direction.Sign() * Settings.SpeedOf(car.Lane, Lanes, direction) * dt;
            Assert.Equal(expected, car.Distance - before[car.Id].Distance, 0.01);
        });
    }

    [Fact]
    public void A_car_that_leaves_the_window_and_comes_back_is_the_same_car_in_the_same_place()
    {
        var here = Around(1000, 20);
        Around(1800, 20); // the bike was elsewhere meanwhile
        var again = Around(1000, 20);

        Assert.Equal(here, again);
    }

    [Fact]
    public void Cars_in_a_lane_keep_their_gap()
    {
        var cars = Around(2000, 33, settings: Settings with { Density = 1 });

        foreach (var lane in cars.GroupBy(car => car.Lane))
        {
            var distances = lane.Select(car => car.Distance).Order().ToList();
            for (var i = 1; i < distances.Count; i++)
                Assert.True(distances[i] - distances[i - 1] >= Settings.CarLength + Settings.MinGap - 0.01f);
        }
    }

    [Fact]
    public void The_slow_lane_is_on_the_right_hand_side_of_travel()
    {
        Assert.Equal(Settings.LaneSpeeds[0], Settings.SpeedOf(0, Lanes, TravelDirection.Right));
        Assert.Equal(Settings.LaneSpeeds[^1], Settings.SpeedOf(Lanes - 1, Lanes, TravelDirection.Right));
        Assert.Equal(Settings.LaneSpeeds[0], Settings.SpeedOf(Lanes - 1, Lanes, TravelDirection.Left));
        Assert.Equal(Settings.LaneSpeeds[^1], Settings.SpeedOf(0, Lanes, TravelDirection.Left));
    }

    [Fact]
    public void The_road_around_the_start_is_empty_when_the_journey_begins()
    {
        var cars = Around(20, 0, settings: Settings with { Density = 1 });

        Assert.All(cars, car => Assert.True(Math.Abs(car.Distance - 20) >= Settings.StartClearance));
    }

    [Fact]
    public void Cars_stay_on_the_highway()
    {
        var cars = Around(Length - 10, 200, settings: Settings with { Density = 1 });

        Assert.All(cars, car => Assert.InRange(car.Distance, Settings.CarLength / 2, Length - Settings.CarLength / 2));
    }

    [Fact]
    public void An_empty_density_gives_an_empty_road()
    {
        Assert.Empty(Around(1000, 10, settings: Settings with { Density = 0 }));
    }
}
