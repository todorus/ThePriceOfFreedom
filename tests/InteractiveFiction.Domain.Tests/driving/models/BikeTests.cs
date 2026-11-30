using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class BikeTests
{
    private static readonly BikeSettings Settings = new()
    {
        MaxSpeed = 60, StartSpeed = 20, Acceleration = 10, Braking = 20, Drag = 1, MaxSteerAngle = 0.4f, SteerRate = 2,
    };

    private static BikeState Step(float horizontal, float vertical, TravelDirection direction, BikeState? state = null, float dt = 0.5f) =>
        Bike.Step(state ?? Bike.Start(Settings), new BikeInput(horizontal, vertical), direction, Settings, dt);

    [Fact]
    public void By_default_it_tops_out_just_over_350_kilometres_per_hour()
    {
        var top = SpeedUnit.KilometresPerHour.FromMetresPerSecond(new BikeSettings().MaxSpeed);

        Assert.InRange(top, 350f, 355f);
    }

    [Fact]
    public void It_starts_at_its_start_speed_in_line_with_the_road()
    {
        Assert.Equal(new BikeState(20, 0), Bike.Start(Settings));
    }

    [Theory]
    [InlineData(TravelDirection.Right, 1f, 25f)]
    [InlineData(TravelDirection.Right, -1f, 10f)]
    [InlineData(TravelDirection.Left, -1f, 25f)]
    [InlineData(TravelDirection.Left, 1f, 10f)]
    public void Pushing_towards_the_direction_of_travel_accelerates_and_away_from_it_brakes(TravelDirection direction, float horizontal, float speed)
    {
        Assert.Equal(speed, Step(horizontal, 0, direction).Speed, 0.001f);
    }

    [Theory]
    [InlineData(TravelDirection.Right, 1f, 1f)]
    [InlineData(TravelDirection.Right, -0.5f, -0.5f)]
    [InlineData(TravelDirection.Left, -1f, 1f)]
    [InlineData(TravelDirection.Left, 0.5f, -0.5f)]
    [InlineData(TravelDirection.Right, 3f, 1f)]
    [InlineData(TravelDirection.Left, 3f, -1f)]
    public void Its_throttle_is_the_input_towards_the_direction_of_travel(TravelDirection direction, float horizontal, float throttle)
    {
        Assert.Equal(throttle, Bike.Throttle(new BikeInput(horizontal, 0), direction));
    }

    [Theory]
    [InlineData(TravelDirection.Right, 1f, 25f)]
    [InlineData(TravelDirection.Left, 1f, 25f)]
    [InlineData(TravelDirection.Right, -1f, 10f)]
    [InlineData(TravelDirection.Left, -1f, 10f)]
    public void The_pedals_accelerate_and_brake_whatever_the_direction_of_travel(TravelDirection direction, float pedals, float speed)
    {
        var next = Bike.Step(Bike.Start(Settings), new BikeInput(0, 0, pedals), direction, Settings, 0.5f);

        Assert.Equal(speed, next.Speed, 0.001f);
    }

    [Theory]
    [InlineData(TravelDirection.Right, 0.25f, 0.5f, 0.75f)]
    [InlineData(TravelDirection.Left, 0.25f, 0.5f, 0.25f)]
    [InlineData(TravelDirection.Right, 1f, 1f, 1f)]
    [InlineData(TravelDirection.Right, -1f, -1f, -1f)]
    [InlineData(TravelDirection.Right, 0f, 3f, 1f)]
    [InlineData(TravelDirection.Right, 0f, -3f, -1f)]
    [InlineData(TravelDirection.Left, 1f, -0.5f, -1f)]
    public void The_pedals_add_to_the_horizontal_input_up_to_full_throttle_or_brake(TravelDirection direction, float horizontal, float pedals, float throttle)
    {
        Assert.Equal(throttle, Bike.Throttle(new BikeInput(horizontal, 0, pedals), direction), 0.0001f);
    }

    [Fact]
    public void The_pedals_against_the_horizontal_input_cancel_out_to_drag()
    {
        var next = Bike.Step(Bike.Start(Settings), new BikeInput(1, 0, -1), TravelDirection.Right, Settings, 0.5f);

        Assert.Equal(19.5f, next.Speed, 0.001f);
    }

    [Fact]
    public void Without_throttle_it_slows_down_by_its_drag()
    {
        Assert.Equal(19.5f, Step(0, 0, TravelDirection.Right).Speed, 0.001f);
    }

    [Fact]
    public void Its_speed_stays_between_standstill_and_its_top_speed()
    {
        Assert.Equal(0, Step(-1, 0, TravelDirection.Right, dt: 10).Speed);
        Assert.Equal(60, Step(1, 0, TravelDirection.Right, dt: 10).Speed);
    }

    [Fact]
    public void Steering_turns_it_towards_the_steer_angle_at_its_rate_and_no_further()
    {
        var turning = Step(0, 1, TravelDirection.Right, dt: 0.1f);
        var turned = Step(0, 1, TravelDirection.Right, dt: 1);

        Assert.Equal(0.2f, turning.Steer, 0.0001f);
        Assert.Equal(0.4f, turned.Steer, 0.0001f);
        Assert.Equal(-0.4f, Step(0, -1, TravelDirection.Right, dt: 1).Steer, 0.0001f);
    }

    [Fact]
    public void Letting_go_turns_it_back_in_line_with_the_road()
    {
        var turned = new BikeState(20, 0.4f);

        Assert.Equal(0.2f, Step(0, 0, TravelDirection.Right, turned, 0.1f).Steer, 0.0001f);
        Assert.Equal(0, Step(0, 0, TravelDirection.Right, turned, 1).Steer);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Steering_up_heads_it_screen_up_and_along_the_direction_of_travel(TravelDirection direction)
    {
        var tangent = Vector2.Normalize(new Vector2(1, 0.2f));
        var normal = HighwaySpine.Normal(tangent);
        var state = new BikeState(30, 0.3f);

        var heading = Bike.Heading(state, tangent, normal, direction);

        Assert.Equal(1, heading.Length(), 0.0001f);
        Assert.True(Vector2.Dot(heading, normal) > 0, "it should head screen up");
        Assert.True(Vector2.Dot(heading, tangent) * direction.Sign() > 0, "it should head along the direction of travel");
        Assert.Equal(30, Bike.Velocity(state, tangent, normal, direction).Length(), 0.001f);
    }

    [Fact]
    public void In_line_with_the_road_it_follows_the_spine()
    {
        var tangent = Vector2.Normalize(new Vector2(1, -0.3f));

        Assert.Equal(-tangent, Bike.Heading(new BikeState(10, 0), tangent, HighwaySpine.Normal(tangent), TravelDirection.Left));
    }

    [Fact]
    public void A_contact_leaves_it_the_speed_it_actually_made_along_its_heading()
    {
        var state = new BikeState(50, 0.2f);
        var heading = Vector2.Normalize(new Vector2(1, 0.2f));

        var collided = Bike.Collide(state, heading * 18, heading);

        Assert.Equal(18, collided.Speed, 0.001f);
        Assert.Equal(0.2f, collided.Steer);
    }

    [Fact]
    public void Sliding_along_at_an_angle_keeps_only_the_part_along_its_heading()
    {
        var heading = Vector2.Normalize(new Vector2(1, 1));

        Assert.Equal(40 * MathF.Cos(MathF.PI / 4), Bike.Collide(new BikeState(50, 0), new Vector2(40, 0), heading).Speed, 0.001f);
    }

    [Theory]
    [InlineData(0f, 10f)]
    [InlineData(-15f, 0f)]
    public void A_contact_pushing_it_sideways_or_back_brings_it_to_a_standstill(float along, float across)
    {
        var collided = Bike.Collide(new BikeState(50, 0), new Vector2(along, across), Vector2.UnitX);

        Assert.Equal(0, collided.Speed);
    }

    [Fact]
    public void A_contact_never_speeds_it_up()
    {
        Assert.Equal(30, Bike.Collide(new BikeState(30, 0), new Vector2(45, 0), Vector2.UnitX).Speed);
    }

    [Fact]
    public void Once_free_it_accelerates_from_the_speed_the_contact_left_it()
    {
        var collided = Bike.Collide(new BikeState(55, 0), new Vector2(12, 0), Vector2.UnitX);

        Assert.Equal(17, Step(1, 0, TravelDirection.Right, collided).Speed, 0.001f);
    }

    [Theory]
    [InlineData(TravelDirection.Right, 0.4f, 1f)]
    [InlineData(TravelDirection.Right, -0.4f, -1f)]
    [InlineData(TravelDirection.Right, 0.1f, 0.25f)]
    [InlineData(TravelDirection.Left, 0.4f, -1f)]
    [InlineData(TravelDirection.Left, -0.1f, 0.25f)]
    [InlineData(TravelDirection.Right, 0f, 0f)]
    public void Its_turn_is_its_steer_as_a_share_of_the_full_steer_seen_from_the_saddle(TravelDirection direction, float steer, float turn)
    {
        Assert.Equal(turn, Bike.Turn(new BikeState(20, steer), direction, Settings), 0.0001f);
    }

    [Fact]
    public void Its_turn_never_goes_past_a_full_turn()
    {
        Assert.Equal(1f, Bike.Turn(new BikeState(20, 2f), TravelDirection.Right, Settings));
    }

    [Fact]
    public void A_bike_that_cannot_steer_never_turns()
    {
        var rigid = Settings with { MaxSteerAngle = 0 };

        Assert.Equal(0f, Bike.Turn(new BikeState(20, 0.3f), TravelDirection.Right, rigid));
    }
}
