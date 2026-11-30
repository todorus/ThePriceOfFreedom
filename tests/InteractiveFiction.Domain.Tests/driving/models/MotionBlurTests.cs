using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class MotionBlurTests
{
    private static readonly MotionBlurSettings Settings = new() { StartSpeed = 150, FullSpeed = 250, MaxStrength = 0.04f };

    [Theory]
    [InlineData(-20f, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(100f, 0f)]
    [InlineData(150f, 0f)]
    [InlineData(175f, 0.25f)]
    [InlineData(200f, 0.5f)]
    [InlineData(250f, 1f)]
    [InlineData(300f, 1f)]
    public void It_builds_up_linearly_within_the_window_and_is_clamped_outside_it(float speed, float expected)
    {
        Assert.Equal(expected, Settings.Amount(speed), 0.0001f);
    }

    [Theory]
    [InlineData(100f, 0f)]
    [InlineData(200f, 0.02f)]
    [InlineData(260f, 0.04f)]
    public void Its_strength_is_the_amount_of_the_maximum(float speed, float expected)
    {
        Assert.Equal(expected, Settings.Strength(speed), 0.0001f);
    }

    [Fact]
    public void The_designer_chooses_the_window()
    {
        var settings = new MotionBlurSettings { StartSpeed = 100, FullSpeed = 300 };

        Assert.Equal(0, settings.Amount(100), 0.0001f);
        Assert.Equal(0.5f, settings.Amount(200), 0.0001f);
        Assert.Equal(1, settings.Amount(300), 0.0001f);
    }

    [Fact]
    public void By_default_it_begins_at_150_and_is_full_at_350_kilometres_per_hour()
    {
        var settings = new MotionBlurSettings();

        Assert.Equal(150, settings.StartSpeed);
        Assert.Equal(350, settings.FullSpeed);
        Assert.Equal(0, settings.Strength(150));
        Assert.Equal(settings.MaxStrength / 2, settings.Strength(250), 0.0001f);
        Assert.Equal(settings.MaxStrength, settings.Strength(350), 0.0001f);
    }

    [Theory]
    [InlineData(200f)]
    [InlineData(120f)]
    public void A_window_with_no_width_is_a_step_at_its_start(float fullSpeed)
    {
        var settings = new MotionBlurSettings { StartSpeed = 200, FullSpeed = fullSpeed };

        Assert.Equal(0, settings.Amount(199.9f));
        Assert.Equal(1, settings.Amount(200));
        Assert.Equal(1, settings.Amount(250));
    }

    [Fact]
    public void It_sanitizes_values_it_cannot_work_with()
    {
        var settings = new MotionBlurSettings { StartSpeed = -50, FullSpeed = -80, MaxStrength = 3, SlewRate = -5 }.Sanitized();

        Assert.Equal(0, settings.StartSpeed);
        Assert.Equal(0, settings.FullSpeed);
        Assert.Equal(1, settings.MaxStrength);
        Assert.Equal(0, settings.SlewRate);
        Assert.Equal(0, new MotionBlurSettings { MaxStrength = -1 }.Strength(300));
    }

    [Fact]
    public void It_follows_the_speed_at_the_speedometers_slew_rate_by_default()
    {
        Assert.Equal(new SpeedometerSettings().SlewRate, new MotionBlurSettings().SlewRate);
        Assert.Equal(25, new MotionBlurSettings { SlewRate = 25 }.Follow.SlewRate);
    }

    [Fact]
    public void A_sudden_drop_fades_the_blur_out_instead_of_cutting_it()
    {
        var settings = new MotionBlurSettings { MaxStrength = 0.04f };
        static float Kmh(SpeedReadout readout) => SpeedUnit.KilometresPerHour.FromMetresPerSecond(readout.Shown);

        // At the bike's top speed, 98 m/s (352.8 km/h): full blur.
        var readout = SpeedReadout.Start(98);
        Assert.Equal(0.04f, settings.Strength(Kmh(readout)), 0.0001f);

        // A quarter of a second after running into traffic at 10 m/s: 83 m/s (298.8 km/h), 0.744 of the way through.
        readout = readout.Step(10, 0.25f, settings.Follow);
        Assert.Equal(83, readout.Shown, 0.0001f);
        Assert.Equal(0.744f * 0.04f, settings.Strength(Kmh(readout)), 0.0001f);

        readout = readout.Step(10, 1f, settings.Follow);
        Assert.Equal(0, settings.Strength(Kmh(readout)));
    }
}
