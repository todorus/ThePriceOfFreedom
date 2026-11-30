using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class HeadlightPatternTests
{
    [Fact]
    public void Each_pool_is_fully_lit_at_its_middle()
    {
        Assert.Equal(1f, HeadlightPattern.Intensity(-0.3f, 0, 0.6f, 0.6f));
        Assert.Equal(1f, HeadlightPattern.Intensity(0.3f, 0, 0.6f, 0.6f));
    }

    [Fact]
    public void Without_separation_there_is_one_pool_in_the_middle()
    {
        Assert.Equal(1f, HeadlightPattern.Intensity(0, 0, 0, 0.5f));
        Assert.Equal(1f, HeadlightPattern.Intensity(0.4f, 0.2f, 0, 0.5f));
    }

    [Theory]
    [InlineData(0f, 0.6f)]
    [InlineData(0.6f, 0.6f)]
    [InlineData(1f, 0.2f)]
    public void Outside_the_beam_it_is_dark(float separation, float softness)
    {
        Assert.Equal(0f, HeadlightPattern.Intensity(1f, 0, separation, softness));
        Assert.Equal(0f, HeadlightPattern.Intensity(0, -1f, separation, softness));
        Assert.Equal(0f, HeadlightPattern.Intensity(0.8f, 0.8f, separation, softness));
    }

    [Fact]
    public void The_beam_is_the_same_on_either_side()
    {
        for (var x = 0f; x <= 1f; x += 0.1f)
        for (var y = -1f; y <= 1f; y += 0.25f)
            Assert.Equal(HeadlightPattern.Intensity(x, y, 0.6f, 0.6f), HeadlightPattern.Intensity(-x, y, 0.6f, 0.6f));
    }

    [Fact]
    public void A_pool_fades_out_towards_its_edge()
    {
        var previous = 1f;
        for (var y = 0f; y <= 1f; y += 0.05f)
        {
            var intensity = HeadlightPattern.Intensity(0.3f, y, 0.6f, 0.8f);
            Assert.InRange(intensity, 0f, previous);
            previous = intensity;
        }

        Assert.InRange(HeadlightPattern.Intensity(0.3f, 0.5f, 0.6f, 0.8f), 0.01f, 0.99f);
    }

    [Fact]
    public void Without_softness_a_pool_has_a_hard_edge()
    {
        Assert.Equal(1f, HeadlightPattern.Intensity(0, 0.99f, 0, 0));
        Assert.Equal(0f, HeadlightPattern.Intensity(0, 1f, 0, 0));
    }

    [Fact]
    public void Separated_pools_are_darker_between_them_than_at_their_middles()
    {
        var between = HeadlightPattern.Intensity(0, 0, 0.8f, 1f);
        Assert.True(between < HeadlightPattern.Intensity(0.4f, 0, 0.8f, 1f));
    }

    [Theory]
    [InlineData(-2f, 5f)]
    [InlineData(3f, -1f)]
    public void Out_of_range_settings_still_give_a_value_from_0_to_1(float separation, float softness)
    {
        for (var x = -1f; x <= 1f; x += 0.2f)
            Assert.InRange(HeadlightPattern.Intensity(x, 0.1f, separation, softness), 0f, 1f);
    }
}
