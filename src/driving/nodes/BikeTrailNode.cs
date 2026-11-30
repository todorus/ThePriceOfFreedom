#nullable enable

using System;
using Godot;
using InteractiveFiction.Driving.Models;
using NVector3 = System.Numerics.Vector3;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The streak of light the bike's tail light leaves behind it. Every time the bike moves (<see cref="OnBikeMoved"/>) it
/// adds its own position to a <see cref="LightTrail"/>, so it marks the light by where it sits. The trail is drawn in
/// world space, so it stays where the bike was: a flat ribbon at the light's height that narrows and fades out with age.
/// It glows: its material emits <see cref="Color"/> at <see cref="Glow"/>, which the scene's environment blooms.
/// </summary>
/// <remarks>Put it under the bike, at its tail light: the bike's front is −Z, so its rear is +Z.</remarks>
[GlobalClass]
public partial class BikeTrailNode : Node3D
{
    private readonly ImmediateMesh _mesh = new();
    private StandardMaterial3D? _material;
    private LightTrail _trail = LightTrail.Empty;
    private double _now;

    /// <summary>The colour of the light.</summary>
    [ExportCategory("Look")]
    [Export]
    public Color Color { get; set; } = new(1f, 0.1f, 0.2f);

    /// <summary>
    /// How brightly the trail glows: the energy of its emission. Above 1 it is brighter than the screen can show, and the
    /// environment's glow spreads it into a halo.
    /// </summary>
    [Export]
    public float Glow { get; set; } = 6f;

    /// <summary>How wide the trail is right behind the light, in metres.</summary>
    [Export]
    public float Width { get; set; } = 0.6f;

    /// <summary>How long the trail takes to fade out, in seconds; the faster the bike, the longer the trail.</summary>
    [Export]
    public float Lifetime { get; set; } = 0.35f;

    /// <summary>How far apart, in metres, the points of the trail are kept.</summary>
    [Export]
    public float MinSpacing { get; set; } = 0.3f;

    /// <summary>
    /// The render layers the trail is drawn on. Add the <c>Player</c> layer (3) so the motion blur leaves it sharp.
    /// </summary>
    [Export(PropertyHint.Layers3DRender)]
    public uint RenderLayers { get; set; } = 1;

    public override void _Ready()
    {
        // Shaded, since an unshaded material ignores emission. The vertex alpha fades the emission along with the rest.
        _material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Roughness = 1f,
        };
        AddChild(new MeshInstance3D
        {
            Name = "Ribbon",
            Mesh = _mesh,
            // In world space, so the trail stays behind where the bike was rather than turning with it.
            TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Layers = RenderLayers,
        });
    }

    /// <summary>The bike has moved, and this light with it. Connect the bike's <c>Moved</c> here.</summary>
    public void OnBikeMoved(Vector3 position, float distance)
    {
        _now += GetPhysicsProcessDeltaTime();
        var light = GlobalPosition;
        _trail = _trail.Add(new NVector3(light.X, light.Y, light.Z), _now, Settings());
        Draw();
    }

    private LightTrailSettings Settings() => new() { Lifetime = Lifetime, MinSpacing = MinSpacing };

    private void Draw()
    {
        _mesh.ClearSurfaces();
        var points = _trail.Points;
        if (points.Count < 2 || _material is null)
            return;

        _material.Emission = Color;
        _material.EmissionEnergyMultiplier = Glow;

        var settings = Settings();
        _mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip, _material);
        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            var position = ToGodot(point.Position);
            var along = ToGodot(points[Math.Min(i + 1, points.Count - 1)].Position) - ToGodot(points[Math.Max(i - 1, 0)].Position);
            along.Y = 0;
            var side = along.LengthSquared() > 1e-8f ? along.Normalized().Cross(Vector3.Up) : Vector3.Zero;
            var fade = LightTrail.Fade(point, _now, settings);
            var half = side * (Width / 2 * fade);
            var color = Color with { A = Color.A * fade };

            _mesh.SurfaceSetColor(color);
            _mesh.SurfaceAddVertex(position - half);
            _mesh.SurfaceSetColor(color);
            _mesh.SurfaceAddVertex(position + half);
        }

        _mesh.SurfaceEnd();
    }

    private static Vector3 ToGodot(NVector3 v) => new(v.X, v.Y, v.Z);
}
