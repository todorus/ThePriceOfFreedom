using System.Numerics;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Domain.Tests.trailer.models;

public sealed class ShotRoadTests
{
    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void The_hero_point_is_at_the_origin_heading_along_the_course(TravelDirection direction)
    {
        var settings = new ShotRoadSettings { Direction = direction, Bend = u => 40 * u };

        var shot = ShotRoad.Drive(DrivingSettings.Default, settings);

        var hero = shot.Frame.PointAt(shot.HeroT, 0);
        Assert.Equal(0, hero.Length(), 0.05f);
        var forward = shot.Frame.Forward(shot.HeroT);
        Assert.Equal(direction.Sign(), forward.X, 0.01f);
        Assert.Equal(settings.Behind, shot.HeroT, 0.5f);
    }

    [Fact]
    public void The_road_is_as_long_as_asked_either_side_of_the_hero_point()
    {
        var settings = new ShotRoadSettings { Behind = 120, Ahead = 380, Bend = u => 30 * MathF.Sin(u * 6) };

        var shot = ShotRoad.Drive(DrivingSettings.Default, settings);

        Assert.Equal(500, shot.Frame.Length, 1f);
        Assert.Single(shot.Drive.Network.Sections);
        Assert.Empty(shot.Drive.Network.Forks);
        Assert.All(shot.Drive.Network.Pieces, piece => Assert.Same(shot.Frame, piece.Frame));
        Assert.Equal(shot.Frame.Length, shot.Drive.Network.Pieces.Max(piece => piece.To), 0.001f);
    }

    [Fact]
    public void Without_a_bend_the_road_is_straight()
    {
        var shot = ShotRoad.Drive(DrivingSettings.Default, new ShotRoadSettings());

        for (var t = 0f; t <= shot.Frame.Length; t += 25)
            Assert.Equal(0, shot.Frame.PointAt(t, 0).Y, 0.01f);
    }

    [Fact]
    public void A_rising_heading_turns_the_road_to_the_riders_left()
    {
        var shot = ShotRoad.Drive(DrivingSettings.Default, new ShotRoadSettings { Bend = u => 60 * u });

        // Riding right, the rider's left is screen up: −Z, the road's normal. A road that keeps turning left curves
        // round to that side both ahead of the hero point and behind it.
        var ahead = shot.Frame.PointAt(shot.Frame.Length, 0);
        var behind = shot.Frame.PointAt(0, 0);
        Assert.True(ahead.Y < -20, $"the road ahead bends to −Z, but ends at {ahead}");
        Assert.True(behind.Y < -5, $"the road behind arrives from −Z, but starts at {behind}");
        Assert.True(shot.Frame.Forward(0).Y > 0.3f, "the road arrives heading towards +Z");
    }

    [Fact]
    public void The_heading_follows_the_bend_relative_to_the_hero_point()
    {
        var settings = new ShotRoadSettings { Behind = 100, Ahead = 100, Bend = u => u <= 0.5f ? 0 : 45 };

        var shot = ShotRoad.Drive(DrivingSettings.Default, settings);

        var end = shot.Frame.Forward(shot.Frame.Length - 5);
        Assert.Equal(-45, MathF.Atan2(end.Y, end.X) * 180 / MathF.PI, 3f);
    }

    [Fact]
    public void The_drive_locates_points_on_the_shots_road()
    {
        var shot = ShotRoad.Drive(DrivingSettings.Default, new ShotRoadSettings { Bend = u => 50 * u });

        var point = shot.Frame.PointAt(shot.HeroT + 60, 3.6f);
        var located = shot.Drive.Network.Locate(point);

        Assert.Equal(shot.HeroT + 60, located.T, 0.5f);
        Assert.Equal(3.6f, located.Offset, 0.05f);
    }

    [Fact]
    public void The_drive_starts_at_the_roads_start_and_never_splits()
    {
        var shot = ShotRoad.Drive(DrivingSettings.Default, new ShotRoadSettings());

        Assert.Equal(0, shot.Drive.Start.T);
        Assert.Null(shot.Drive.Network.OpenFork);
        Assert.Same(shot.Drive, shot.Drive.Opening());
    }
}
