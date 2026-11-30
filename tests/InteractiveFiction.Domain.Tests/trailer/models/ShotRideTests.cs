using System.Numerics;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Domain.Tests.trailer.models;

public sealed class ShotRideTests
{
    private const float Step = 1f / 240;

    private static ShotDrive Road(TravelDirection direction = TravelDirection.Right) =>
        ShotRoad.Drive(DrivingSettings.Default, new ShotRoadSettings { Direction = direction, Bend = u => 30 * u });

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void The_ride_ends_exactly_at_the_hero_point_in_its_lane(TravelDirection direction)
    {
        var road = Road(direction);
        var settings = new ShotRideSettings { Lane = 2 };

        var poses = ShotRide.Poses(road, settings, Step);

        var last = poses[^1];
        var lane = road.Section.LaneOffset(road.Drive.Layout, 2);
        Assert.Equal(road.Frame.PointAt(road.HeroT, lane), last.Position);
        Assert.Equal(road.HeroT, last.T);
        Assert.Equal(1, last.U, 0.0001f);
    }

    [Fact]
    public void The_steps_are_as_far_apart_as_the_bike_rides_in_one()
    {
        var road = Road();
        var settings = new ShotRideSettings { Speed = 80, Length = 40, Weave = u => 3 * MathF.Sin(u * 5) };

        var poses = ShotRide.Poses(road, settings, Step);

        for (var i = 1; i < poses.Count; i++)
            Assert.Equal(80 * Step, Vector2.Distance(poses[i - 1].Position, poses[i].Position), 0.01f);
        Assert.InRange(poses[0].U, 0, 0.02f);
    }

    [Fact]
    public void The_weave_moves_the_ride_to_the_riders_left()
    {
        var road = Road(TravelDirection.Left);
        var settings = new ShotRideSettings { Lane = 1, Weave = u => 2.5f * u };

        var poses = ShotRide.Poses(road, settings, Step);

        var located = road.Drive.Network.Locate(poses[^1].Position);
        var lane = road.Section.LaneOffset(road.Drive.Layout, 1);
        // Riding left, the rider's left is screen down: a lower offset.
        Assert.Equal(lane - 2.5f, located.Offset, 0.05f);
    }

    [Fact]
    public void Every_step_faces_along_the_ride()
    {
        var road = Road();
        var settings = new ShotRideSettings { Weave = u => 4 * u };

        var poses = ShotRide.Poses(road, settings, Step);

        for (var i = 1; i < poses.Count - 1; i++)
        {
            var along = Vector2.Normalize(poses[i + 1].Position - poses[i - 1].Position);
            Assert.True(Vector2.Dot(along, poses[i].Heading) > 0.999f);
        }
    }

    [Fact]
    public void A_ride_of_no_length_is_the_hero_point_alone()
    {
        var road = Road();

        var poses = ShotRide.Poses(road, new ShotRideSettings { Length = 0 }, Step);

        Assert.Single(poses);
        Assert.Equal(road.HeroT, poses[0].T);
    }
}
