using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class BikeLeanTests
{
    private static readonly BikeLeanSettings Settings = new()
    {
        MaxAngle = 0.5f, StartSpeed = 36, FullSpeed = 216, Rate = 2,
    };

    // 36 km/h is 10 m/s and 216 km/h is 60 m/s, so the window runs from 10 to 60 m/s.

    [Fact]
    public void By_default_it_leans_a_quarter_turn_at_most_and_only_at_speed()
    {
        var defaults = new BikeLeanSettings();

        Assert.InRange(defaults.MaxAngle, 0.4f, 0.5f);
        Assert.True(defaults.StartSpeed > 0);
        Assert.True(defaults.FullSpeed > defaults.StartSpeed);
    }

    [Fact]
    public void Without_a_turn_it_stays_upright()
    {
        Assert.Equal(0f, BikeLean.Target(0, 60, Settings));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(5f)]
    [InlineData(10f)]
    public void At_or_below_the_start_speed_it_stays_upright(float speed)
    {
        Assert.Equal(0f, BikeLean.Target(1, speed, Settings), 0.0001f);
    }

    [Theory]
    [InlineData(60f)]
    [InlineData(98f)]
    public void At_or_above_the_full_speed_a_full_turn_leans_it_all_the_way(float speed)
    {
        Assert.Equal(0.5f, BikeLean.Target(1, speed, Settings), 0.0001f);
    }

    [Fact]
    public void A_low_speed_leans_it_less_than_a_high_one()
    {
        Assert.Equal(0.25f, BikeLean.Target(1, 35, Settings), 0.0001f);
        Assert.True(BikeLean.Target(1, 20, Settings) < BikeLean.Target(1, 50, Settings));
    }

    [Theory]
    [InlineData(1f, 0.5f)]
    [InlineData(-1f, -0.5f)]
    [InlineData(0.5f, 0.25f)]
    [InlineData(-3f, -0.5f)]
    public void It_leans_the_way_it_turns_and_no_further_than_a_full_turn(float turn, float lean)
    {
        Assert.Equal(lean, BikeLean.Target(turn, 60, Settings), 0.0001f);
    }

    [Fact]
    public void A_window_with_no_width_is_a_step_at_its_start()
    {
        var step = Settings with { FullSpeed = 36 };

        Assert.Equal(0f, BikeLean.Target(1, 9.9f, step));
        Assert.Equal(0.5f, BikeLean.Target(1, 10, step), 0.0001f);
    }

    [Fact]
    public void It_eases_towards_the_target_at_its_rate()
    {
        Assert.Equal(0.2f, BikeLean.Step(0, 0.5f, Settings, 0.1f), 0.0001f);
        Assert.Equal(-0.2f, BikeLean.Step(0, -0.5f, Settings, 0.1f), 0.0001f);
        Assert.Equal(0.3f, BikeLean.Step(0.5f, 0, Settings, 0.1f), 0.0001f);
    }

    [Fact]
    public void It_lands_on_the_target_and_never_past_it()
    {
        Assert.Equal(0.5f, BikeLean.Step(0.45f, 0.5f, Settings, 0.1f));
        Assert.Equal(0.5f, BikeLean.Step(0, 0.5f, Settings, 10));
    }

    [Fact]
    public void Its_settings_are_kept_in_a_range_it_can_handle()
    {
        var wild = new BikeLeanSettings { MaxAngle = 5, StartSpeed = -10, FullSpeed = -20, Rate = -1 }.Sanitized();

        Assert.Equal(MathF.PI / 2, wild.MaxAngle);
        Assert.Equal(0, wild.StartSpeed);
        Assert.Equal(0, wild.FullSpeed);
        Assert.Equal(0, wild.Rate);
    }
}
