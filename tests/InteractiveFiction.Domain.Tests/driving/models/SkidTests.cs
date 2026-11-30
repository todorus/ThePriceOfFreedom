using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class SkidTests
{
    private static readonly SkidSettings Settings = new() { StartSpeed = 20, FullSpeed = 220 };

    [Theory]
    [InlineData(-10f, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(20f, 0f)]
    [InlineData(70f, 0.25f)]
    [InlineData(120f, 0.5f)]
    [InlineData(220f, 1f)]
    [InlineData(350f, 1f)]
    public void At_full_brake_it_builds_up_linearly_with_speed_and_is_clamped_outside_the_window(float speed, float expected)
    {
        Assert.Equal(expected, Settings.Amount(speed, -1), 0.0001f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void Without_braking_it_never_skids(float throttle)
    {
        Assert.Equal(0, Settings.Amount(300, throttle));
    }

    [Theory]
    [InlineData(-0.5f, 220f, 0.5f)]
    [InlineData(-0.5f, 120f, 0.25f)]
    [InlineData(-2f, 220f, 1f)]
    public void It_is_the_brake_times_the_speed_window(float throttle, float speed, float expected)
    {
        Assert.Equal(expected, Settings.Amount(speed, throttle), 0.0001f);
    }

    [Fact]
    public void The_faster_the_bike_brakes_the_harder_it_skids()
    {
        Assert.True(Settings.Amount(60, -1) < Settings.Amount(120, -1));
        Assert.True(Settings.Amount(120, -1) < Settings.Amount(200, -1));
    }

    [Fact]
    public void By_default_it_begins_at_10_and_is_full_at_250_kilometres_per_hour()
    {
        var settings = new SkidSettings();

        Assert.Equal(10, settings.StartSpeed);
        Assert.Equal(250, settings.FullSpeed);
        Assert.Equal(0, settings.Amount(10, -1));
        Assert.Equal(0.5f, settings.Amount(130, -1), 0.0001f);
        Assert.Equal(1, settings.Amount(250, -1), 0.0001f);
    }

    [Theory]
    [InlineData(200f)]
    [InlineData(120f)]
    public void A_window_with_no_width_is_a_step_at_its_start(float fullSpeed)
    {
        var settings = new SkidSettings { StartSpeed = 200, FullSpeed = fullSpeed };

        Assert.Equal(0, settings.Amount(199, -1));
        Assert.Equal(1, settings.Amount(200, -1));
    }

    [Fact]
    public void Sanitizing_keeps_speeds_positive_and_the_window_the_right_way_round()
    {
        var settings = new SkidSettings { StartSpeed = -5, FullSpeed = -10 }.Sanitized();

        Assert.Equal(0, settings.StartSpeed);
        Assert.Equal(0, settings.FullSpeed);
    }
}
