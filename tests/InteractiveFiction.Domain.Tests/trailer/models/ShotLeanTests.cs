using InteractiveFiction.Driving.Models;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Domain.Tests.trailer.models;

public sealed class ShotLeanTests
{
    private const float Step = 1f / 240;
    private const float Speed = 80;

    private static (ShotDrive Road, System.Collections.Immutable.ImmutableList<RidePose> Poses) Ride(
        TravelDirection direction, Func<float, float>? weave)
    {
        var road = ShotRoad.Drive(DrivingSettings.Default, new ShotRoadSettings { Direction = direction, Bend = u => 20 * u });
        return (road, ShotRide.Poses(road, new ShotRideSettings { Speed = Speed, Weave = weave }, Step));
    }

    private static IReadOnlyList<float> Turns(
        TravelDirection direction, Func<float, float>? weave, ShotLeanSettings settings)
    {
        var (road, poses) = Ride(direction, weave);
        return ShotLean.Turns(poses, road.Frame, DrivingSettings.Default.Bike, Speed, settings);
    }

    [Fact]
    public void Keeping_to_the_lane_the_rider_never_turns()
    {
        Assert.All(Turns(TravelDirection.Right, null, new ShotLeanSettings()), turn => Assert.Equal(0, turn, 0.01f));
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Weaving_to_the_left_the_rider_turns_left(TravelDirection direction)
    {
        var turns = Turns(direction, u => 3 * u * u, new ShotLeanSettings());

        Assert.True(turns[^1] > 0.05f, $"turns {turns[^1]} at the hero point");
    }

    [Fact]
    public void The_turn_is_the_games_own_for_the_steer()
    {
        var (road, poses) = Ride(TravelDirection.Right, u => 3 * u * u);
        var bike = DrivingSettings.Default.Bike;

        var turns = ShotLean.Turns(poses, road.Frame, bike, Speed, new ShotLeanSettings());

        var steer = ShotLean.Steer(poses[^1], road.Frame);
        Assert.Equal(Bike.Turn(new BikeState(Speed, steer), TravelDirection.Right, bike), turns[^1], 0.0001f);
    }

    [Fact]
    public void Scaling_turns_further_but_never_past_a_full_turn()
    {
        var plain = Turns(TravelDirection.Right, u => 3 * u * u, new ShotLeanSettings());
        var doubled = Turns(TravelDirection.Right, u => 3 * u * u, new ShotLeanSettings { Scale = 2 });
        var huge = Turns(TravelDirection.Right, u => 3 * u * u, new ShotLeanSettings { Scale = 100 });

        Assert.Equal(Math.Min(plain[^1] * 2, 1), doubled[^1], 0.001f);
        Assert.Equal(1, huge[^1], 0.0001f);
    }

    [Fact]
    public void A_fixed_turn_eases_in_and_holds_at_the_hero_point()
    {
        var turns = Turns(TravelDirection.Right, null, new ShotLeanSettings { Mode = ShotLeanMode.Fixed, Turn = -0.8f });

        Assert.Equal(0, turns[0], 0.0001f);
        Assert.Equal(-0.8f, turns[^1], 0.0001f);
        for (var i = 1; i < turns.Count; i++)
            Assert.True(turns[i] <= turns[i - 1] + 1e-6f);
    }

    [Fact]
    public void Upright_never_turns_whatever_the_ride_does()
    {
        Assert.All(
            Turns(TravelDirection.Right, u => 4 * u * u, new ShotLeanSettings { Mode = ShotLeanMode.Upright }),
            turn => Assert.Equal(0f, turn));
    }

    [Fact]
    public void The_preview_leans_as_the_games_bike_settles()
    {
        Assert.Equal(BikeLean.Target(0.5f, Speed, new BikeLeanSettings()), ShotLean.PreviewAngle(0.5f, Speed));
    }
}
