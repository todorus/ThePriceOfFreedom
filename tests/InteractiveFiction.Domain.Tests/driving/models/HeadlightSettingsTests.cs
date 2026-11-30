using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class HeadlightSettingsTests
{
    [Fact]
    public void The_defaults_are_already_sane()
    {
        var defaults = new HeadlightSettings();
        Assert.Equal(defaults, defaults.Sanitized());
    }

    [Fact]
    public void The_defaults_are_cheap_enough_for_traffic()
    {
        var defaults = new HeadlightSettings();
        Assert.False(defaults.CastShadows);
        Assert.Equal(0f, defaults.FogEnergy);
    }

    [Fact]
    public void Nothing_is_negative_once_sanitized()
    {
        var s = new HeadlightSettings
        {
            Energy = -1, Range = -5, FogEnergy = -2, LensSpacing = -1, LensSize = -1, LensGlow = -3, TailGlow = -4,
        }.Sanitized();

        Assert.Equal(0f, s.Energy);
        Assert.Equal(0.1f, s.Range);
        Assert.Equal(0f, s.FogEnergy);
        Assert.Equal(0f, s.LensSpacing);
        Assert.Equal(0.01f, s.LensSize);
        Assert.Equal(0f, s.LensGlow);
        Assert.Equal(0f, s.TailGlow);
    }

    [Fact]
    public void The_beam_stays_narrower_than_a_half_turn()
    {
        Assert.Equal(HeadlightSettings.MaxSpread, new HeadlightSettings { Spread = 4 }.Sanitized().Spread);
        Assert.Equal(0.01f, new HeadlightSettings { Spread = 0 }.Sanitized().Spread);
        Assert.Equal(-HeadlightSettings.MaxSpread, new HeadlightSettings { Pitch = -4 }.Sanitized().Pitch);
    }

    [Fact]
    public void Shape_and_colours_are_kept_from_0_to_1()
    {
        var s = new HeadlightSettings
        {
            BeamSeparation = 2, BeamSoftness = -1, BeamColor = new Vector3(2, -1, 0.5f), TailColor = new Vector3(-1, 3, 1),
        }.Sanitized();

        Assert.Equal(1f, s.BeamSeparation);
        Assert.Equal(0f, s.BeamSoftness);
        Assert.Equal(new Vector3(1, 0, 0.5f), s.BeamColor);
        Assert.Equal(new Vector3(0, 1, 1), s.TailColor);
    }
}
