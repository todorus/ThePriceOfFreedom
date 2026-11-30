#nullable enable

using System;
using System.Linq;
using Godot;
using InteractiveFiction.Roads.Models;
using NumericsVector3 = System.Numerics.Vector3;

namespace InteractiveFiction.Roads.Nodes;

/// <summary>
/// Draws lines on a map's ground plane as glowing flat ribbons, such as the roads or a route. It is handed the lines
/// as pairs of points (start, end, start, end, …) relative to this node, and every call replaces what it drew before.
/// Give two of them a different <see cref="Lift"/> to draw one over the other.
/// <para>
/// With a <see cref="Reveal"/>, new lines draw themselves in, in the order they are given: a route from its origin
/// to its destination. With a <see cref="FadeOut"/>, the lines replaced fade away instead of vanishing at once, under
/// the new ones while they draw in, so several sets of lines can show at once. With a <see cref="PulsePeriod"/>, the
/// current lines pulse towards <see cref="PulseColor"/>; lines fading out do not.
/// </para>
/// </summary>
public partial class MapLinesNode : Node3D
{
    private StandardMaterial3D? _material;
    private StandardMaterial3D? _pulseMaterial;

    // The lines last given, and the layer that draws them; the layers fading out are only children.
    private Vector3[] _segments = [];
    private Layer? _current;

    /// <summary>The lines' colour. It glows when the scene's environment has glow on.</summary>
    [ExportCategory("Look")]
    [Export] public Color Color { get; set; } = new(0.2f, 1f, 0.35f);

    /// <summary>How brightly the lines glow; above 1 they bloom with the environment's glow.</summary>
    [Export] public float Energy { get; set; } = 2f;

    /// <summary>How wide each line is, in map units.</summary>
    [Export] public float Width { get; set; } = 0.03f;

    /// <summary>How far above the ground plane the lines lie; the higher of two overlapping sets is drawn on top.</summary>
    [Export] public float Lift { get; set; } = 0.01f;

    /// <summary>
    /// How long new lines take to draw themselves in, in seconds, from the first point given to the last; 0 shows them
    /// at once.
    /// </summary>
    [ExportCategory("Animation")]
    [Export(PropertyHint.Range, "0,5,0.05,or_greater")] public float Reveal { get; set; }

    /// <summary>
    /// How long replaced or cleared lines take to fade away, in seconds; 0 removes them at once. Lines replaced while
    /// they still draw in fade from as far as they got.
    /// </summary>
    [Export(PropertyHint.Range, "0,5,0.05,or_greater")] public float FadeOut { get; set; }

    /// <summary>How long one pulse of the current lines takes, in seconds; 0 keeps them steady.</summary>
    [Export(PropertyHint.Range, "0,5,0.05,or_greater")] public float PulsePeriod { get; set; }

    /// <summary>How far the lines' colour pulses towards <see cref="PulseColor"/>: 0 not at all, 1 all the way.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float PulseStrength { get; set; } = 0.25f;

    /// <summary>The colour the current lines pulse towards.</summary>
    [Export] public Color PulseColor { get; set; } = Colors.White;

    /// <summary>
    /// Replaces the lines drawn with these: every two points are one line. An empty list clears them. The same lines
    /// as the ones drawn change nothing, so a reveal under way is not started over.
    /// </summary>
    public void ShowSegments(Vector3[] segments)
    {
        var pairs = segments.Length / 2 * 2;
        segments = pairs == segments.Length ? segments : segments[..pairs];
        if (_current is not null ? segments.AsSpan().SequenceEqual(_segments) : segments.Length == 0)
            return;

        Retire();
        _segments = segments;
        if (segments.Length == 0)
            return;

        _current = new Layer(this);
        if (PulsePeriod > 0 && IsInsideTree())
            StartPulse(_current);
        if (Reveal > 0 && IsInsideTree())
        {
            var layer = _current;
            var line = segments.Select(ToNumerics).ToArray();
            layer.Reveal = layer.Instance.CreateTween();
            layer.Reveal.TweenMethod(
                Callable.From<float>(progress => Draw(layer.Mesh, LineReveal.Revealed(line, progress).Select(ToGodot).ToArray())),
                0f, 1f, Reveal);
        }
        else
            Draw(_current.Mesh, segments);
    }

    /// <summary>Lets the current lines go: they fade out and are removed, or are removed at once.</summary>
    private void Retire()
    {
        if (_current is not { } layer)
            return;
        _current = null;
        layer.Reveal?.Kill();
        layer.Pulse?.Kill();
        layer.Instance.MaterialOverride = Material();

        if (FadeOut > 0 && IsInsideTree())
        {
            // Transparency rather than dimming: an unlit ribbon is black, and would hide the roads under it.
            var fade = layer.Instance.CreateTween();
            fade.TweenProperty(layer.Instance, GeometryInstance3D.PropertyName.Transparency.ToString(), 1f, FadeOut);
            fade.TweenCallback(Callable.From(layer.Instance.QueueFree));
        }
        else
            layer.Instance.QueueFree();
    }

    /// <summary>Pulses the layer's colour towards <see cref="PulseColor"/> and back, until it is retired.</summary>
    private void StartPulse(Layer layer)
    {
        // Only the current layer pulses, so one pulsing material does; retired layers go back to the steady one.
        var material = PulseMaterial();
        material.Emission = Color;
        layer.Instance.MaterialOverride = material;

        var half = PulsePeriod / 2;
        var emission = BaseMaterial3D.PropertyName.Emission.ToString();
        layer.Pulse = layer.Instance.CreateTween().SetLoops();
        layer.Pulse.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        layer.Pulse.TweenProperty(material, emission, Color.Lerp(PulseColor, PulseStrength), half);
        layer.Pulse.TweenProperty(material, emission, Color, half);
    }

    private void Draw(ImmediateMesh mesh, Vector3[] segments)
    {
        mesh.ClearSurfaces();
        if (segments.Length < 2)
            return;

        mesh.SurfaceBegin(Godot.Mesh.PrimitiveType.Triangles);
        for (var i = 0; i + 1 < segments.Length; i += 2)
            AddRibbon(mesh, segments[i], segments[i + 1]);
        mesh.SurfaceEnd();
    }

    /// <summary>
    /// A flat quad along the line, as wide as <see cref="Width"/>. It runs half a width past both ends, so lines
    /// that meet at an angle leave no gap at the corner.
    /// </summary>
    private void AddRibbon(ImmediateMesh mesh, Vector3 start, Vector3 end)
    {
        var lift = new Vector3(0, Lift, 0);
        var along = new Vector3(end.X - start.X, 0, end.Z - start.Z);
        along = along.LengthSquared() > 0 ? along.Normalized() : Vector3.Right;
        var half = Width / 2;
        var side = new Vector3(-along.Z, 0, along.X) * half;
        var from = start + lift - along * half;
        var to = end + lift + along * half;

        foreach (var corner in new[] { from - side, from + side, to + side, from - side, to + side, to - side })
            mesh.SurfaceAddVertex(corner);
    }

    private StandardMaterial3D Material() =>
        _material ??= new StandardMaterial3D
        {
            AlbedoColor = Colors.Black,
            EmissionEnabled = true,
            Emission = Color,
            EmissionEnergyMultiplier = Energy,
            SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
            DisableReceiveShadows = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };

    private StandardMaterial3D PulseMaterial() =>
        _pulseMaterial ??= (StandardMaterial3D)Material().Duplicate();

    private static NumericsVector3 ToNumerics(Vector3 point) => new(point.X, point.Y, point.Z);

    private static Vector3 ToGodot(NumericsVector3 point) => new(point.X, point.Y, point.Z);

    /// <summary>
    /// One set of lines: its own mesh, so it can draw in or fade out while another set shows. Tweens run on the
    /// instance, so removing it stops them.
    /// </summary>
    private sealed class Layer
    {
        public Layer(MapLinesNode owner)
        {
            Mesh = new ImmediateMesh();
            Instance = new MeshInstance3D
            {
                Mesh = Mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = owner.Material(),
            };
            owner.AddChild(Instance, false, InternalMode.Front);
        }

        public ImmediateMesh Mesh { get; }

        public MeshInstance3D Instance { get; }

        public Tween? Reveal { get; set; }

        public Tween? Pulse { get; set; }
    }
}
