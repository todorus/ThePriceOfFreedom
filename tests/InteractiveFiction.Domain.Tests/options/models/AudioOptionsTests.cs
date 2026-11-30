using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Domain.Tests.options.models;

public sealed class AudioOptionsTests
{
    [Fact]
    public void Music_starts_at_seventy_percent_and_other_volumes_start_as_mixed()
    {
        Assert.Equal(new AudioOptions(0.7f, 1f, 1f), AudioOptions.Default);
        Assert.Equal(AudioOptions.Default, GameOptions.Default.Audio);
    }

    [Fact]
    public void Volumes_within_bounds_are_kept()
    {
        var options = new AudioOptions(0f, 0.35f, 1f);

        Assert.Equal(options, options.Clamped());
    }

    [Theory]
    [InlineData(-0.5f, AudioOptions.MinVolume)]
    [InlineData(float.NegativeInfinity, AudioOptions.MinVolume)]
    [InlineData(1.5f, AudioOptions.MaxVolume)]
    [InlineData(float.PositiveInfinity, AudioOptions.MaxVolume)]
    public void Each_volume_is_brought_within_bounds(float volume, float expected)
    {
        Assert.Equal(new AudioOptions(expected, 0.5f, 0.5f), new AudioOptions(volume, 0.5f, 0.5f).Clamped());
        Assert.Equal(new AudioOptions(0.5f, expected, 0.5f), new AudioOptions(0.5f, volume, 0.5f).Clamped());
        Assert.Equal(new AudioOptions(0.5f, 0.5f, expected), new AudioOptions(0.5f, 0.5f, volume).Clamped());
    }

    [Fact]
    public void Invalid_volumes_fall_back_to_their_own_defaults()
    {
        Assert.Equal(AudioOptions.Default, new AudioOptions(float.NaN, float.NaN, float.NaN).Clamped());
    }

    [Fact]
    public void The_game_options_bring_their_audio_within_bounds()
    {
        var options = GameOptions.Default with { Audio = new AudioOptions(2f, -1f, float.NaN) };

        Assert.Equal(new AudioOptions(1f, 0f, 1f), options.Clamped().Audio);
    }

    [Fact]
    public void Game_options_with_other_volumes_are_other_options()
    {
        Assert.NotEqual(GameOptions.Default, GameOptions.Default with { Audio = new AudioOptions(0.5f) });
    }
}
