#nullable enable

using System;
using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The smoke the bike's rear tyre burns off while it skids: white spheres that puff out behind the bike, rise, swell
/// and fade. How much it smokes follows the skid (<see cref="OnSkidChanged"/>): none while the bike does not skid, up
/// to <see cref="MaxPuffs"/> alive at once at a full skid, so the faster the bike brakes, the more it smokes. The puffs
/// are left in world space, so they stay where the bike was rather than riding along with it. It is presentation only.
/// </summary>
/// <remarks>
/// Put it under the bike, at its rear tyre on the road: the bike's front is −Z, so its rear is +Z. It builds its own
/// process material and sphere, so it needs no setup in the scene. Connect the skid's <c>SkidChanged</c> to
/// <see cref="OnSkidChanged"/>; the connection may be deferred. The look is read once, when it enters the tree.
/// </remarks>
[GlobalClass]
public partial class BurnoutSmokeNode : GpuParticles3D
{
    /// <summary>
    /// The fastest the puffs are left behind, in metres per second: a little over the bike's top speed. It sets how far
    /// behind the bike the smoke is still drawn.
    /// </summary>
    private const float ReachSpeed = 100f;

    private float _amount;

    /// <summary>The colour of the smoke; its alpha is how thick a fresh puff is.</summary>
    [ExportCategory("Look")]
    [Export]
    public Color Color { get; set; } = new(1f, 1f, 1f, 0.85f);

    /// <summary>
    /// How brightly the smoke glows, so it shows in the dark: the energy of its emission. 0 leaves it lit by the scene
    /// alone.
    /// </summary>
    [Export(PropertyHint.Range, "0,4,0.01,or_greater")]
    public float Glow { get; set; } = 0.35f;

    /// <summary>How big a fresh puff is: the radius of its sphere, in metres.</summary>
    [Export(PropertyHint.Range, "0.01,2,0.01,or_greater,suffix:m")]
    public float Radius { get; set; } = 0.22f;

    /// <summary>How many times its first size a puff swells to before it is gone.</summary>
    [Export(PropertyHint.Range, "1,10,0.1,or_greater")]
    public float Growth { get; set; } = 4f;

    /// <summary>How long a puff lasts, in seconds.</summary>
    [ExportCategory("Puffs")]
    [Export(PropertyHint.Range, "0.1,5,0.05,or_greater,suffix:s")]
    public float PuffLifetime { get; set; } = 1.2f;

    /// <summary>How many puffs are alive at once at a full skid; a lighter skid has fewer.</summary>
    [Export(PropertyHint.Range, "1,512,1,or_greater")]
    public int MaxPuffs { get; set; } = 160;

    /// <summary>How fast a puff leaves the tyre, backwards, in metres per second.</summary>
    [Export(PropertyHint.Range, "0,20,0.1,or_greater,suffix:m/s")]
    public float PuffSpeed { get; set; } = 3f;

    /// <summary>How far, in degrees, a puff may leave away from straight back and a little up.</summary>
    [Export(PropertyHint.Range, "0,180,1,suffix:°")]
    public float PuffSpread { get; set; } = 30f;

    /// <summary>How quickly the puffs rise, in metres per second squared.</summary>
    [Export(PropertyHint.Range, "0,10,0.1,or_greater,suffix:m/s²")]
    public float Rise { get; set; } = 1.5f;

    /// <summary>
    /// How much of the bike's own speed a fresh puff carries, from 0 (left standing where it was made) to 1 (riding
    /// along with the bike).
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float Carry { get; set; } = 0.1f;

    public override void _Ready()
    {
        var growth = MathF.Max(Growth, 1);
        var radius = MathF.Max(Radius, 0.01f);
        var lifetime = MathF.Max(PuffLifetime, 0.1f);

        var swell = new Curve();
        swell.AddPoint(new Vector2(0, 1 / growth));
        swell.AddPoint(new Vector2(1, 1));

        var fade = new Gradient();
        fade.SetColor(0, Colors.White);
        fade.SetColor(1, Colors.White with { A = 0 });

        ProcessMaterial = new ParticleProcessMaterial
        {
            // Back and a little up, in the bike's frame; the puffs leave it in world space.
            Direction = new Vector3(0, 0.35f, 1).Normalized(),
            Spread = PuffSpread,
            InitialVelocityMin = PuffSpeed * 0.5f,
            InitialVelocityMax = PuffSpeed,
            InheritVelocityRatio = Carry,
            Gravity = new Vector3(0, Rise, 0),
            DampingMin = 1f,
            DampingMax = 2f,
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = radius,
            ScaleMin = growth * 0.7f,
            ScaleMax = growth,
            ScaleCurve = new CurveTexture { Curve = swell },
            Color = Color,
            ColorRamp = new GradientTexture1D { Gradient = fade },
        };

        // Shaded, since an unshaded material ignores emission. The vertex alpha fades the emission along with the rest.
        DrawPass1 = new SphereMesh
        {
            Radius = radius,
            Height = radius * 2,
            RadialSegments = 12,
            Rings = 6,
            Material = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 1f,
                EmissionEnabled = Glow > 0,
                Emission = Color,
                EmissionEnergyMultiplier = Glow,
            },
        };

        Amount = Math.Max(MaxPuffs, 1);
        Lifetime = lifetime;
        LocalCoords = false;
        CastShadow = ShadowCastingSetting.Off;
        // The puffs trail behind the bike, its +Z, as far as the fastest bike leaves them in one lifetime.
        var reach = lifetime * ReachSpeed;
        VisibilityAabb = new Aabb(new Vector3(-20, -2, -20), new Vector3(40, 12, 40 + reach));
        Smoke();
    }

    /// <summary>
    /// How hard the tyre skids, from 0 (not at all) to 1 (full). Connect the skid's <c>SkidChanged</c> here.
    /// </summary>
    public void OnSkidChanged(float amount)
    {
        _amount = Math.Clamp(amount, 0, 1);
        if (IsNodeReady())
            Smoke();
    }

    private void Smoke()
    {
        AmountRatio = _amount;
        Emitting = _amount > 0;
    }
}
