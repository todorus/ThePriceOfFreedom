using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class ArrivalSequenceTests
{
    private static readonly ArrivalSettings Settings = new() { SlowDownTime = 2, HoldTime = 0.3f, FadeTime = 0.5f };

    [Theory]
    [InlineData(-1f, 1f)]
    [InlineData(0f, 1f)]
    [InlineData(0.5f, 0.75f)]
    [InlineData(1f, 0.5f)]
    [InlineData(2f, 0f)]
    [InlineData(5f, 0f)]
    public void The_simulation_slows_evenly_to_a_standstill_over_the_slow_down_and_stays_paused(float elapsed, float scale)
    {
        Assert.Equal(scale, ArrivalSequence.At(elapsed, Settings).TimeScale, 0.0001f);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(2f, 0f)]
    [InlineData(2.3f, 0f)]
    [InlineData(2.55f, 0.5f)]
    [InlineData(2.8f, 1f)]
    [InlineData(4f, 1f)]
    public void The_screen_fades_only_after_the_paused_picture_has_held(float elapsed, float fade)
    {
        Assert.Equal(fade, ArrivalSequence.At(elapsed, Settings).Fade, 0.0001f);
    }

    [Fact]
    public void It_finishes_once_the_screen_is_black()
    {
        Assert.False(ArrivalSequence.At(2.79f, Settings).Finished);
        Assert.True(ArrivalSequence.At(2.8f, Settings).Finished);
        Assert.True(ArrivalSequence.At(10f, Settings).Finished);
    }

    [Fact]
    public void Phases_that_take_no_time_are_steps()
    {
        var instant = new ArrivalSettings { SlowDownTime = 0, HoldTime = 0, FadeTime = 0 };

        Assert.Equal(new ArrivalFrame(0, 1, true), ArrivalSequence.At(0, instant));
    }

    [Fact]
    public void Negative_durations_count_as_none()
    {
        var odd = new ArrivalSettings { SlowDownTime = -1, HoldTime = -1, FadeTime = 1 };

        Assert.Equal(new ArrivalFrame(0, 0.5f, false), ArrivalSequence.At(0.5f, odd));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(2f)]
    [InlineData(5f)]
    public void The_slow_down_alone_slows_as_an_arrival_does(float elapsed)
    {
        Assert.Equal(ArrivalSequence.At(elapsed, Settings).TimeScale, ArrivalSequence.SlowDown(elapsed, Settings).TimeScale);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(2.55f)]
    [InlineData(100f)]
    public void The_slow_down_alone_never_fades_nor_finishes(float elapsed)
    {
        var frame = ArrivalSequence.SlowDown(elapsed, Settings);

        Assert.Equal(0f, frame.Fade);
        Assert.False(frame.Finished);
    }

    [Fact]
    public void The_slow_down_alone_stays_paused()
    {
        Assert.Equal(new ArrivalFrame(0, 0, false), ArrivalSequence.SlowDown(100, Settings));
    }
}
