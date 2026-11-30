using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class SpeedometerTests
{
    private static readonly SpeedometerSettings Settings = new() { SlewRate = 60 };

    [Theory]
    [InlineData(SpeedUnit.KilometresPerHour, 10f, 36f)]
    [InlineData(SpeedUnit.MilesPerHour, 10f, 22.369363f)]
    [InlineData(SpeedUnit.MilesPerHour, 0f, 0f)]
    public void It_converts_metres_per_second_to_its_unit(SpeedUnit unit, float metresPerSecond, float expected)
    {
        Assert.Equal(expected, unit.FromMetresPerSecond(metresPerSecond), 0.0001f);
    }

    [Fact]
    public void It_starts_by_showing_the_speed_it_is_given()
    {
        Assert.Equal(28, SpeedReadout.Start(28).Shown);
        Assert.Equal(0, SpeedReadout.Start(-3).Shown);
    }

    [Fact]
    public void Ordinary_acceleration_and_braking_are_shown_as_they_happen()
    {
        var readout = SpeedReadout.Start(30);

        Assert.Equal(30 + 14f / 60, readout.Step(30 + 14f / 60, 1f / 60, Settings).Shown, 0.0001f);
        Assert.Equal(30 - 30f / 60, readout.Step(30 - 30f / 60, 1f / 60, Settings).Shown, 0.0001f);
    }

    [Fact]
    public void A_sudden_drop_is_shown_falling_at_its_slew_rate()
    {
        var readout = SpeedReadout.Start(60).Step(20, 0.25f, Settings);

        Assert.Equal(45, readout.Shown, 0.0001f);
        Assert.Equal(30, readout.Step(20, 0.25f, Settings).Shown, 0.0001f);
    }

    [Fact]
    public void It_arrives_at_the_new_speed_without_overshooting()
    {
        var readout = SpeedReadout.Start(60);
        for (var tick = 0; tick < 60; ++tick)
            readout = readout.Step(20, 1f / 60, Settings);

        Assert.Equal(20, readout.Shown);
    }

    [Fact]
    public void A_sudden_rise_climbs_at_its_slew_rate_too()
    {
        Assert.Equal(15, SpeedReadout.Start(0).Step(50, 0.25f, Settings).Shown, 0.0001f);
    }

    [Fact]
    public void Going_back_in_time_or_a_negative_rate_leaves_it_where_it_is()
    {
        var readout = SpeedReadout.Start(40);

        Assert.Equal(40, readout.Step(10, -1, Settings).Shown);
        Assert.Equal(40, readout.Step(10, 1, new SpeedometerSettings { SlewRate = -5 }).Shown);
    }

    [Fact]
    public void It_never_shows_a_negative_speed()
    {
        Assert.Equal(0, SpeedReadout.Start(1).Step(-10, 1, Settings).Shown);
    }

    [Theory]
    [InlineData(SpeedUnit.KilometresPerHour, 35.7f, "129")]
    [InlineData(SpeedUnit.MilesPerHour, 35.7f, "80")]
    [InlineData(SpeedUnit.KilometresPerHour, 0f, "0")]
    public void It_shows_whole_numbers_in_its_unit(SpeedUnit unit, float shown, string expected)
    {
        Assert.Equal(expected, new SpeedReadout(shown).Value(unit));
    }

    [Theory]
    [InlineData(SpeedUnit.KilometresPerHour, "km/h")]
    [InlineData(SpeedUnit.MilesPerHour, "mph")]
    public void Its_unit_shows_beside_the_number(SpeedUnit unit, string expected)
    {
        Assert.Equal(expected, unit.Suffix());
    }
}
