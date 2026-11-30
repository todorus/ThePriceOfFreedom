using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Domain.Tests.options.models;

public sealed class TextOptionsTests
{
    [Fact]
    public void The_defaults_read_at_90_and_fast_forward_at_720()
    {
        Assert.Equal(90f, TextOptions.Default.RevealSpeed);
        Assert.Equal(720f, TextOptions.Default.FastForwardSpeed);
        Assert.Equal(TextOptions.Default, GameOptions.Default.Text);
    }

    [Fact]
    public void Speeds_within_bounds_are_kept()
    {
        var options = new TextOptions(120f, 900f);

        Assert.Equal(options, options.Clamped());
    }

    [Theory]
    [InlineData(0f, TextOptions.MinSpeed)]
    [InlineData(-50f, TextOptions.MinSpeed)]
    [InlineData(1_000_000f, TextOptions.MaxSpeed)]
    [InlineData(float.PositiveInfinity, TextOptions.MaxSpeed)]
    [InlineData(float.NaN, TextOptions.DefaultRevealSpeed)]
    public void The_reveal_speed_is_brought_within_bounds(float speed, float expected)
    {
        Assert.Equal(expected, new TextOptions(speed, TextOptions.MaxSpeed).Clamped().RevealSpeed);
    }

    [Theory]
    [InlineData(0f, TextOptions.MinSpeed)]
    [InlineData(1_000_000f, TextOptions.MaxSpeed)]
    [InlineData(float.NaN, TextOptions.DefaultFastForwardSpeed)]
    public void The_fast_forward_speed_is_brought_within_bounds(float speed, float expected)
    {
        Assert.Equal(expected, new TextOptions(TextOptions.MinSpeed, speed).Clamped().FastForwardSpeed);
    }

    [Fact]
    public void Fast_forward_is_never_slower_than_reading()
    {
        var clamped = new TextOptions(300f, 100f).Clamped();

        Assert.Equal(300f, clamped.RevealSpeed);
        Assert.Equal(300f, clamped.FastForwardSpeed);
    }

    [Fact]
    public void The_fast_forward_time_scale_is_the_reveal_speed_as_a_share_of_the_fast_forward_speed()
    {
        Assert.Equal(0.125f, TextOptions.Default.FastForwardTimeScale);
        Assert.Equal(1f, new TextOptions(300f, 100f).FastForwardTimeScale);
    }

    [Fact]
    public void Game_options_clamp_every_group()
    {
        var options = new GameOptions(new TextOptions(0f, 1_000_000f));

        Assert.Equal(new TextOptions(TextOptions.MinSpeed, TextOptions.MaxSpeed), options.Clamped().Text);
    }
}
