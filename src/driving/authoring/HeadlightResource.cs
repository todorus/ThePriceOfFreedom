#nullable enable

using System.Collections.Generic;
using Godot;
using InteractiveFiction.Driving.Models;
using NVector3 = System.Numerics.Vector3;

namespace InteractiveFiction.Driving.Authoring;

/// <summary>
/// How a vehicle's headlights look, authored as a <c>.tres</c>: the beam that lights the road ahead, and the lenses that
/// glow on the front and rear. A <c>HeadlightNode</c> reads it once with
/// <see cref="ToHeadlightSettings"/>. Lengths are in metres, angles in degrees. Untick <see cref="BeamEnabled"/> or
/// <see cref="LensesEnabled"/> to switch either off.
/// </summary>
[Tool]
[GlobalClass]
public partial class HeadlightResource : Resource
{
    private static readonly HeadlightSettings Defaults = new();

    private bool _beamEnabled = Defaults.BeamEnabled;
    private Color _beamColor = ToColor(Defaults.BeamColor);
    private float _energy = Defaults.Energy;
    private float _range = Defaults.Range;
    private float _spread = Mathf.RadToDeg(Defaults.Spread);
    private float _pitch = Mathf.RadToDeg(Defaults.Pitch);
    private float _fogEnergy = Defaults.FogEnergy;
    private bool _castShadows = Defaults.CastShadows;
    private float _beamSeparation = Defaults.BeamSeparation;
    private float _beamSoftness = Defaults.BeamSoftness;

    private bool _lensesEnabled = Defaults.LensesEnabled;
    private float _lensSpacing = Defaults.LensSpacing;
    private float _lensSize = Defaults.LensSize;
    private float _lensGlow = Defaults.LensGlow;
    private Color _tailColor = ToColor(Defaults.TailColor);
    private float _tailGlow = Defaults.TailGlow;

    /// <summary>Whether there is a beam: a spot light that lights the road, and anything else, ahead.</summary>
    [ExportCategory("Beam")]
    [Export]
    public bool BeamEnabled { get => _beamEnabled; set => Set(ref _beamEnabled, value); }

    /// <summary>The colour of the beam, and of the headlight lenses.</summary>
    [Export(PropertyHint.ColorNoAlpha)]
    public Color BeamColor { get => _beamColor; set => Set(ref _beamColor, value); }

    /// <summary>How bright the beam is.</summary>
    [Export(PropertyHint.Range, "0,32,0.1,or_greater")]
    public float Energy { get => _energy; set => Set(ref _energy, value); }

    /// <summary>How far the beam reaches. Short keeps it cheap: it costs for every pixel it lights.</summary>
    [Export(PropertyHint.Range, "1,100,0.5,or_greater,suffix:m")]
    public float Range { get => _range; set => Set(ref _range, value); }

    /// <summary>The angle between the middle of the beam and its edge.</summary>
    [Export(PropertyHint.Range, "1,89,0.5,suffix:°")]
    public float Spread { get => _spread; set => Set(ref _spread, value); }

    /// <summary>How far the beam is tilted down from straight ahead.</summary>
    [Export(PropertyHint.Range, "-30,60,0.5,suffix:°")]
    public float Pitch { get => _pitch; set => Set(ref _pitch, value); }

    /// <summary>How much the beam lights the volumetric fog. 0 leaves the fog alone, which is cheapest.</summary>
    [Export(PropertyHint.Range, "0,16,0.1,or_greater")]
    public float FogEnergy { get => _fogEnergy; set => Set(ref _fogEnergy, value); }

    /// <summary>Whether the beam casts shadows. Each shadowed beam costs a lot: keep it to the bike's.</summary>
    [Export]
    public bool CastShadows { get => _castShadows; set => Set(ref _castShadows, value); }

    /// <summary>
    /// How far apart the beam's two pools of light are: 0 gives one pool, 1 puts them halfway to either edge. Only a
    /// beam that casts shadows is shaped; one without lights a plain cone.
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float BeamSeparation { get => _beamSeparation; set => Set(ref _beamSeparation, value); }

    /// <summary>How softly each pool of light fades out, from 0 (a hard edge) to 1 (softest). Only with shadows.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float BeamSoftness { get => _beamSoftness; set => Set(ref _beamSoftness, value); }

    /// <summary>Whether the lenses glow: headlights on the front, tail lights on the rear.</summary>
    [ExportCategory("Lenses")]
    [Export]
    public bool LensesEnabled { get => _lensesEnabled; set => Set(ref _lensesEnabled, value); }

    /// <summary>How far apart the two lenses on either end are; 0 gives one lens in the middle.</summary>
    [Export(PropertyHint.Range, "0,3,0.05,suffix:m")]
    public float LensSpacing { get => _lensSpacing; set => Set(ref _lensSpacing, value); }

    /// <summary>How wide each lens is; it is half as high.</summary>
    [Export(PropertyHint.Range, "0.05,1,0.01,suffix:m")]
    public float LensSize { get => _lensSize; set => Set(ref _lensSize, value); }

    /// <summary>How brightly the headlight lenses glow. Above 1 the scene's glow spreads them into a halo.</summary>
    [Export(PropertyHint.Range, "0,16,0.1,or_greater")]
    public float LensGlow { get => _lensGlow; set => Set(ref _lensGlow, value); }

    /// <summary>The colour of the tail light lenses.</summary>
    [Export(PropertyHint.ColorNoAlpha)]
    public Color TailColor { get => _tailColor; set => Set(ref _tailColor, value); }

    /// <summary>How brightly the tail light lenses glow.</summary>
    [Export(PropertyHint.Range, "0,16,0.1,or_greater")]
    public float TailGlow { get => _tailGlow; set => Set(ref _tailGlow, value); }

    /// <summary>The headlights as the drive uses them.</summary>
    public HeadlightSettings ToHeadlightSettings() => new()
    {
        BeamEnabled = BeamEnabled,
        BeamColor = ToVector(BeamColor),
        Energy = Energy,
        Range = Range,
        Spread = Mathf.DegToRad(Spread),
        Pitch = Mathf.DegToRad(Pitch),
        FogEnergy = FogEnergy,
        CastShadows = CastShadows,
        BeamSeparation = BeamSeparation,
        BeamSoftness = BeamSoftness,
        LensesEnabled = LensesEnabled,
        LensSpacing = LensSpacing,
        LensSize = LensSize,
        LensGlow = LensGlow,
        TailColor = ToVector(TailColor),
        TailGlow = TailGlow,
    };

    private static Color ToColor(NVector3 rgb) => new(rgb.X, rgb.Y, rgb.Z);

    private static NVector3 ToVector(Color color) => new(color.R, color.G, color.B);

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        EmitChanged();
    }
}
