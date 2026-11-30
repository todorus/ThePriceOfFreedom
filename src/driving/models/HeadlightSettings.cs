using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How a vehicle's headlights look: the beam that lights the road ahead of it, and the lenses that glow on its front and
/// rear. Lengths are in metres, angles in radians, colours linear RGB from 0 to 1. The defaults are a traffic car's: a
/// beam without shadows that leaves the fog alone, since many of them are on screen at once.
/// </summary>
public sealed record HeadlightSettings
{
    /// <summary>Whether there is a beam at all: a spot light that lights the road, and anything else, ahead.</summary>
    public bool BeamEnabled { get; init; } = true;

    /// <summary>The colour of the beam, and of the headlight lenses.</summary>
    public Vector3 BeamColor { get; init; } = new(1f, 0.92f, 0.8f);

    /// <summary>How bright the beam is.</summary>
    public float Energy { get; init; } = 20f;

    /// <summary>How far the beam reaches. Short keeps it cheap: it costs for every pixel it lights.</summary>
    public float Range { get; init; } = 28f;

    /// <summary>The angle between the middle of the beam and its edge.</summary>
    public float Spread { get; init; } = 0.52f;

    /// <summary>How far the beam is tilted down from straight ahead.</summary>
    public float Pitch { get; init; } = 0.14f;

    /// <summary>How much the beam lights the volumetric fog. 0 leaves the fog alone, which is cheapest.</summary>
    public float FogEnergy { get; init; }

    /// <summary>Whether the beam casts shadows. Each shadowed beam costs a lot: keep it to one or two.</summary>
    public bool CastShadows { get; init; }

    /// <summary>
    /// How far apart the beam's two pools of light are, across its width: 0 gives one pool in the middle, 1 puts them
    /// halfway to either edge. Only a beam that casts shadows is shaped; one without lights a plain cone.
    /// </summary>
    public float BeamSeparation { get; init; } = 0.6f;

    /// <summary>How softly each pool of light fades out, from 0 (a hard edge) to 1 (softest). Only with shadows.</summary>
    public float BeamSoftness { get; init; } = 0.6f;

    /// <summary>Whether the lenses glow: headlights on the front, tail lights on the rear.</summary>
    public bool LensesEnabled { get; init; } = true;

    /// <summary>How far apart the two lenses on either end are; 0 gives one lens in the middle.</summary>
    public float LensSpacing { get; init; } = 1.3f;

    /// <summary>How big each lens is: its width, and half that high.</summary>
    public float LensSize { get; init; } = 0.35f;

    /// <summary>How brightly the headlight lenses glow. Above 1 the scene's glow spreads them into a halo.</summary>
    public float LensGlow { get; init; } = 4f;

    /// <summary>The colour of the tail light lenses.</summary>
    public Vector3 TailColor { get; init; } = new(1f, 0.08f, 0.12f);

    /// <summary>How brightly the tail light lenses glow.</summary>
    public float TailGlow { get; init; } = 3f;

    /// <summary>The widest beam a spot light can cast: just short of a half turn across.</summary>
    public const float MaxSpread = 1.57f;

    /// <summary>These settings with every value in a range the headlights can handle.</summary>
    public HeadlightSettings Sanitized() => this with
    {
        BeamColor = Vector3.Clamp(BeamColor, Vector3.Zero, Vector3.One),
        Energy = MathF.Max(Energy, 0),
        Range = MathF.Max(Range, 0.1f),
        Spread = Math.Clamp(Spread, 0.01f, MaxSpread),
        Pitch = Math.Clamp(Pitch, -MaxSpread, MaxSpread),
        FogEnergy = MathF.Max(FogEnergy, 0),
        BeamSeparation = Math.Clamp(BeamSeparation, 0, 1),
        BeamSoftness = Math.Clamp(BeamSoftness, 0, 1),
        LensSpacing = MathF.Max(LensSpacing, 0),
        LensSize = MathF.Max(LensSize, 0.01f),
        LensGlow = MathF.Max(LensGlow, 0),
        TailColor = Vector3.Clamp(TailColor, Vector3.Zero, Vector3.One),
        TailGlow = MathF.Max(TailGlow, 0),
    };
}
