namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How <see cref="SpineGenerator"/> lays out a highway's spine. Lengths are in metres, angles in radians. The same
/// settings always give the same spine. Every drive gives it its own seed (<see cref="DriveSeedPart.Spine"/>).
/// </summary>
public sealed record SpineSettings
{
    /// <summary>Picks one highway out of every highway these settings can give.</summary>
    public int Seed { get; init; } = 1;

    /// <summary>How long the highway is.</summary>
    public float Length { get; init; } = 4000f;

    /// <summary>The distance between two of the control points the curve passes through.</summary>
    public float ControlSpacing { get; init; } = 80f;

    /// <summary>How far the road may turn from one control point to the next.</summary>
    public float MaxBend { get; init; } = 0.2f;

    /// <summary>
    /// How far the road may turn away from screen right, overall, so it weaves but always reads as running across
    /// the screen.
    /// </summary>
    public float MaxDrift { get; init; } = 0.35f;

    /// <summary>The distance between two samples of the finished spine.</summary>
    public float SampleSpacing { get; init; } = 4f;

    /// <summary>These settings with every value in a range the generator can work with.</summary>
    public SpineSettings Sanitized() => this with
    {
        Length = MathF.Max(Length, 1),
        ControlSpacing = MathF.Max(ControlSpacing, 1),
        MaxBend = Math.Clamp(MaxBend, 0, MathF.PI / 4),
        MaxDrift = Math.Clamp(MaxDrift, 0, MathF.PI / 3),
        SampleSpacing = MathF.Max(SampleSpacing, 0.1f),
    };
}
