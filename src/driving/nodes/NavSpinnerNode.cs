#nullable enable

using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// An indeterminate spinner: an arc of <see cref="Sweep"/> degrees going round <see cref="TurnsPerSecond"/> times a
/// second. It is the placeholder of the nav display's rerouting indicator, in <c>scenes/nav_rerouting.tscn</c>. It only
/// turns while it is visible.
/// </summary>
[GlobalClass]
public partial class NavSpinnerNode : Control
{
    private float _radius = 18f;
    private float _thickness = 4f;
    private float _sweep = 270f;
    private Color _color = new(0.95f, 0.97f, 1f);
    private float _angle;

    /// <summary>How far from its centre the middle of the arc runs, in pixels.</summary>
    [Export(PropertyHint.Range, "1,200,0.5,or_greater")]
    public float Radius
    {
        get => _radius;
        set
        {
            _radius = value;
            UpdateMinimumSize();
            QueueRedraw();
        }
    }

    /// <summary>How thick the arc is, in pixels.</summary>
    [Export(PropertyHint.Range, "0.5,50,0.5,or_greater")]
    public float Thickness
    {
        get => _thickness;
        set
        {
            _thickness = value;
            UpdateMinimumSize();
            QueueRedraw();
        }
    }

    /// <summary>How much of the circle the arc covers, in degrees.</summary>
    [Export(PropertyHint.Range, "1,359,1")]
    public float Sweep
    {
        get => _sweep;
        set
        {
            _sweep = value;
            QueueRedraw();
        }
    }

    /// <summary>How many times a second the arc goes round.</summary>
    [Export(PropertyHint.Range, "0,5,0.05,or_greater")] public float TurnsPerSecond { get; set; } = 1.2f;

    /// <summary>The arc's colour.</summary>
    [Export]
    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            QueueRedraw();
        }
    }

    public override Vector2 _GetMinimumSize() => Vector2.One * (2 * _radius + _thickness);

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
            return;
        _angle = Mathf.PosMod(_angle + (float)delta * TurnsPerSecond * Mathf.Tau, Mathf.Tau);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var sweep = Mathf.DegToRad(Mathf.Clamp(_sweep, 1, 359));
        DrawArc(Size / 2, _radius, _angle, _angle + sweep, 48, _color, _thickness, true);
    }
}
