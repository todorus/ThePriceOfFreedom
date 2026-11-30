using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class GantryLayoutTests
{
    private static readonly DrivingSettings Settings = DrivingSettings.Default with
    {
        Spine = new SpineSettings { Seed = 4 },
    };

    // 30 m start inset + 3000 m + 500 m run-out: a 3530 m highway.
    private static readonly Drive Right = Drive.Generate(Settings, TravelDirection.Right, RoutePlan.Straight(3000));
    private static readonly Drive Left = Drive.Generate(Settings, TravelDirection.Left, RoutePlan.Straight(3000));
    private static readonly GantrySettings Config = new();

    [Fact]
    public void The_same_drive_and_seed_give_the_same_gantries()
    {
        Assert.Equal(GantryLayout.Place(Right, Config), GantryLayout.Place(Right, Config));
        Assert.NotEqual(
            GantryLayout.Place(Right, Config).Select(gantry => gantry.Distance),
            GantryLayout.Place(Right, Config with { Seed = 2 }).Select(gantry => gantry.Distance));
    }

    [Fact]
    public void Gantries_stand_now_and_then_along_the_whole_highway()
    {
        var gantries = GantryLayout.Place(Right, Config);

        Assert.InRange(gantries.Count, 5, 12);
        Assert.Equal(Enumerable.Range(0, gantries.Count), gantries.Select(gantry => gantry.Index));
        Assert.All(gantries, gantry => Assert.InRange(gantry.Distance, Config.EndMargin, Right.Spine.Length - Config.EndMargin));
        foreach (var (a, b) in gantries.Zip(gantries.Skip(1)))
        {
            // A gap is one step, or two around the start where one is left out.
            var gap = b.Distance - a.Distance;
            Assert.InRange(gap, Config.Spacing * (1 - Config.SpacingJitter) - 1e-3f, 2 * Config.Spacing * (1 + Config.SpacingJitter));
        }
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void No_gantry_stands_near_where_the_bike_starts(TravelDirection direction)
    {
        var drive = direction == TravelDirection.Right ? Right : Left;
        foreach (var seed in Enumerable.Range(1, 20))
        {
            Assert.All(GantryLayout.Place(drive, Config with { Seed = seed }),
                gantry => Assert.True(MathF.Abs(gantry.Distance - drive.StartDistance) >= Config.StartClearance));
        }
    }

    [Fact]
    public void Gantries_stand_on_the_spine_facing_the_direction_of_travel()
    {
        foreach (var (drive, sign) in new[] { (Right, 1), (Left, -1) })
        {
            Assert.All(GantryLayout.Place(drive, Config), gantry =>
            {
                Assert.Equal(drive.Spine.PositionAt(gantry.Distance), gantry.Position);
                Assert.Equal(drive.Spine.TangentAt(gantry.Distance) * sign, gantry.Forward);
                Assert.Equal(1, gantry.Forward.Length(), 3);
            });
        }
    }

    [Fact]
    public void Both_directions_place_the_gantries_in_the_same_spots_away_from_either_start()
    {
        var right = GantryLayout.Place(Right, Config with { StartClearance = 0 }).Select(gantry => gantry.Distance);
        var left = GantryLayout.Place(Left, Config with { StartClearance = 0 }).Select(gantry => gantry.Distance);

        Assert.Equal(right, left);
    }

    [Fact]
    public void A_highway_too_short_for_its_margins_has_none()
    {
        var drive = Drive.Generate(Settings with { Arrival = new ArrivalSettings { RunOut = 0 } }, TravelDirection.Right, RoutePlan.Straight(0));

        Assert.Empty(GantryLayout.Place(drive, Config));
    }
}
