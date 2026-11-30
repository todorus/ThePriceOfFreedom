#nullable enable

using Godot;
using InteractiveFiction.Driving.Models;
using NVector3 = System.Numerics.Vector3;

namespace InteractiveFiction.Driving.Dto;

/// <summary>
/// Carries what a vehicle's headlights are drawn with to the <c>HeadlightNode</c>s that draw them: the settings, the
/// picture a shadowed beam projects, and the lenses' mesh and materials. Built once (<see cref="From"/>) and shared by every
/// vehicle with the same look, so a road full of traffic holds one beam picture and two lens materials.
/// </summary>
/// <remarks>Reference counted, so it is freed once no vehicle holds it.</remarks>
public partial class HeadlightLookDto : RefCounted
{
    /// <summary>How many pixels across the beam's picture is.</summary>
    private const int ProjectorSize = 128;

    /// <summary>How deep a lens is, for how wide it is: deep enough to stick out of the vehicle and catch the camera.</summary>
    private const float LensDepthRatio = 0.5f;

    public HeadlightSettings Settings { get; private init; } = new();

    /// <summary>
    /// The picture the beam projects: its pools of light, white on black. Only a beam that casts shadows has one: Godot
    /// places a projector with the light's shadow, and without one the picture lands in the wrong place or not at all.
    /// </summary>
    public Texture2D? Projector { get; private init; }

    /// <summary>One lens, centred on where it sits.</summary>
    public Mesh? Lens { get; private init; }

    /// <summary>The glowing material of the headlight lenses.</summary>
    public Material? FrontLens { get; private init; }

    /// <summary>The glowing material of the tail light lenses.</summary>
    public Material? TailLens { get; private init; }

    /// <summary>The look of headlights with <paramref name="settings"/>.</summary>
    public static HeadlightLookDto From(HeadlightSettings settings)
    {
        var s = settings.Sanitized();
        return new HeadlightLookDto
        {
            Settings = s,
            Projector = s.BeamEnabled && s.CastShadows ? BuildProjector(s) : null,
            Lens = s.LensesEnabled ? new BoxMesh { Size = new Vector3(s.LensSize, s.LensSize / 2, s.LensSize * LensDepthRatio) } : null,
            FrontLens = s.LensesEnabled ? Glowing(s.BeamColor, s.LensGlow) : null,
            TailLens = s.LensesEnabled ? Glowing(s.TailColor, s.TailGlow) : null,
        };
    }

    /// <summary>How far a lens sticks out of the vehicle's front or rear.</summary>
    public float LensDepth => Settings.LensSize * LensDepthRatio;

    private static ImageTexture BuildProjector(HeadlightSettings s)
    {
        var image = Image.CreateEmpty(ProjectorSize, ProjectorSize, false, Image.Format.Rgba8);
        for (var row = 0; row < ProjectorSize; row++)
        for (var column = 0; column < ProjectorSize; column++)
        {
            // Pixel centres, from −1 to 1 across; the top row is the top of the beam.
            var x = (column + 0.5f) / ProjectorSize * 2 - 1;
            var y = 1 - (row + 0.5f) / ProjectorSize * 2;
            var intensity = HeadlightPattern.Intensity(x, y, s.BeamSeparation, s.BeamSoftness);
            image.SetPixel(column, row, new Color(intensity, intensity, intensity));
        }

        // With mipmaps, so the beam stays smooth wherever it lands.
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static StandardMaterial3D Glowing(NVector3 rgb, float glow)
    {
        var color = new Color(rgb.X, rgb.Y, rgb.Z);
        // Shaded, since an unshaded material ignores emission.
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = glow,
        };
    }
}
