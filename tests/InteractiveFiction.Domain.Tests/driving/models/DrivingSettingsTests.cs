using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class DrivingSettingsTests
{
    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Traffic_can_be_configured_independently_for_the_same_drive(TravelDirection direction)
    {
        var drive = Drive.Generate(DrivingSettings.Default, direction, 3000, forks: 2, seed: 1);
        var quiet = new TrafficRoad(new TrafficSettings { Density = 0 }, drive.Layout,
            drive.Spine.Length, direction, drive.StartDistance);
        var busy = quiet with { Settings = new TrafficSettings { Density = 1 } };
        var bike = new SpinePoint(drive.StartDistance, drive.Layout.LaneOffset(1));

        Assert.Empty(TrafficFlow.Start(quiet, bike).Cars);
        Assert.NotEmpty(TrafficFlow.Start(busy, bike).Cars);
        Assert.Equal(direction.StartOn(drive.Spine.Length, drive.Settings.Bike.StartDistance), busy.StartDistance);
    }

    [Fact]
    public void Longer_car_bounds_require_more_room_for_a_lane_change()
    {
        var drive = Drive.Generate(DrivingSettings.Default, TravelDirection.Right, 3000, forks: 2, seed: 1);
        var road = new TrafficRoad(
            new TrafficSettings { CarLength = 4.6f, MinGap = 6, LaneSpeeds = [25f] },
            drive.Layout, drive.Spine.Length, drive.Direction, drive.StartDistance);
        var car = new TrafficCar(new TrafficCarId(0, 1), 0, 1000, 25);
        var neighbour = new TrafficCar(new TrafficCarId(1, 1), 1, 1012, 25);

        Assert.True(TrafficFlow.HasRoom([car, neighbour], car, 1, road));
        Assert.False(TrafficFlow.HasRoom([car, neighbour], car, 1,
            road with { Settings = road.Settings with { CarLength = 8 } }));
    }

    [Fact]
    public void Seeded_settings_give_the_spine_and_the_junctions_their_own_seed_of_the_drive_and_change_nothing_else()
    {
        var settings = DrivingSettings.Default;

        var seeded = settings.Seeded(42);

        Assert.Equal(DriveSeed.For(42, DriveSeedPart.Spine), seeded.Spine.Seed);
        Assert.Equal(DriveSeed.For(42, DriveSeedPart.Junction), seeded.Junction.Seed);
        Assert.Equal(settings.Spine with { Seed = seeded.Spine.Seed }, seeded.Spine);
        Assert.Equal(settings.Splits, seeded.Splits);
        Assert.Equal(settings.Junction with { Seed = seeded.Junction.Seed }, seeded.Junction);
        Assert.Equal(settings with { Spine = seeded.Spine, Junction = seeded.Junction }, seeded);
    }
}
