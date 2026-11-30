#nullable enable

using Godot;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// A camera move through the frozen shot: a path to draw in the editor, which a camera follows from its first point to
/// its last over <see cref="Frames"/> frames, looking at <see cref="Target"/> (the hero point by default) or along the
/// path. Put it under the <see cref="ShotReelNode"/>; it is captured as a numbered image for every frame.
/// </summary>
/// <remarks>
/// Give it a child <c>Camera3D</c> and connect <see cref="PlacedEventHandler"/> to its <c>set_global_transform</c>,
/// <see cref="FovChangedEventHandler"/> to its <c>set_fov</c> and <see cref="SelectedEventHandler"/> to its
/// <c>make_current</c>. In the editor the camera stands at <see cref="PreviewFrame"/>: tick its Preview to look through
/// it, and scrub the frame.
/// </remarks>
[Tool]
[GlobalClass]
public partial class ShotMoveNode : Path3D, IShot
{
    /// <summary>Where the camera is at the frame shown. Connect it to the camera's <c>set_global_transform</c>.</summary>
    [Signal] public delegate void PlacedEventHandler(Transform3D transform);

    /// <summary>The camera's field of view at the frame shown. Connect it to the camera's <c>set_fov</c>.</summary>
    [Signal] public delegate void FovChangedEventHandler(float fov);

    /// <summary>The move is shown: the camera should be the one looked through. Connect it to its <c>make_current</c>.</summary>
    [Signal] public delegate void SelectedEventHandler();

    /// <summary>How many frames the move takes, first point to last.</summary>
    [ExportCategory("Move")]
    [Export(PropertyHint.Range, "2,1000,1,or_greater")]
    public int Frames { get; set; } = 48;

    /// <summary>How the move speeds up and slows down.</summary>
    [Export] public ShotEase Ease { get; set; } = ShotEase.InOut;

    /// <summary>Whether the camera looks along the path rather than at <see cref="Target"/>.</summary>
    [Export] public bool FollowPath { get; set; }

    /// <summary>What the camera looks at, in world space: the hero point, where the bike is frozen, is the origin.</summary>
    [Export] public Vector3 Target { get; set; } = new(0, 0.8f, 0);

    /// <summary>The field of view at the first frame.</summary>
    [ExportCategory("Lens")]
    [Export(PropertyHint.Range, "1,179,0.1,suffix:°")]
    public float FovFrom { get; set; } = 50f;

    /// <summary>The field of view at the last frame.</summary>
    [Export(PropertyHint.Range, "1,179,0.1,suffix:°")]
    public float FovTo { get; set; } = 50f;

    /// <summary>The frame the camera stands at in the editor.</summary>
    [ExportCategory("Editor")]
    [Export(PropertyHint.Range, "0,1000,1,or_greater")]
    public int PreviewFrame { get; set; }

    public string ShotName => Name;

    int IShot.Frames => Mathf.Max(Frames, 2);

    public void Show(int frame)
    {
        Place(frame);
        EmitSignal(SignalName.Selected);
    }

    public override void _Process(double delta)
    {
        // In the editor the camera follows the path, the look and the preview frame as they are edited.
        if (Engine.IsEditorHint())
            Place(Mathf.Clamp(PreviewFrame, 0, Mathf.Max(Frames, 2) - 1));
    }

    private void Place(int frame)
    {
        var frames = Mathf.Max(Frames, 2);
        var u = ShotMove.Progress(frame, frames, Ease);
        EmitSignal(SignalName.Placed, Pose(u));
        EmitSignal(SignalName.FovChanged, Mathf.Lerp(FovFrom, FovTo, u));
    }

    /// <summary>Where the camera is, and which way it looks, <paramref name="u"/> of the way along the path.</summary>
    private Transform3D Pose(float u)
    {
        var length = Curve?.GetBakedLength() ?? 0;
        if (Curve is null || length <= 0)
            return LookingAt(GlobalPosition, Target);

        var at = GlobalTransform * Curve.SampleBaked(u * length, true);
        if (!FollowPath)
            return LookingAt(at, Target);
        var ahead = GlobalTransform * Curve.SampleBaked(Mathf.Min(u * length + 0.5f, length), true);
        var behind = GlobalTransform * Curve.SampleBaked(Mathf.Max(u * length - 0.5f, 0), true);
        return LookingAt(at, at + (ahead - behind));
    }

    private static Transform3D LookingAt(Vector3 from, Vector3 target)
    {
        var direction = target - from;
        if (direction.LengthSquared() < 1e-8f)
            return new Transform3D(Basis.Identity, from);
        var up = Mathf.Abs(direction.Normalized().Dot(Vector3.Up)) > 0.999f ? Vector3.Forward : Vector3.Up;
        return new Transform3D(Basis.LookingAt(direction, up), from);
    }
}
