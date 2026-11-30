#nullable enable

using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The fog the highway hangs over: a volumetric <see cref="FogVolume"/>, drawn by <c>under_fog.gdshader</c>, that glows
/// from below. One box is far smaller than the highway, so it follows the camera across the ground, keeping
/// <see cref="Offset"/> from the point the camera looks at, and at its own height. The shader works in world space, so
/// the fog stays put while the box moves.
/// </summary>
/// <remarks>Needs the Forward+ renderer and the environment's volumetric fog on, reaching far enough down.</remarks>
[GlobalClass]
public partial class UnderFogNode : FogVolume
{
    /// <summary>
    /// Where the box's middle stays from the point on the road the camera looks at, along X and Z. The camera looks
    /// down across the road towards −Z, so the box reaches further that way.
    /// </summary>
    [Export] public Vector2 Offset { get; set; } = new(0, -70);

    /// <summary>Where the camera is. Connect the driving camera's <c>Framed</c> here.</summary>
    public void OnCameraFramed(Transform3D transform, float fieldOfView, Vector2 flow)
    {
        var forward = -transform.Basis.Z;
        if (forward.Y > -1e-4f)
            return;
        var focus = transform.Origin + forward * (-transform.Origin.Y / forward.Y);
        GlobalPosition = new Vector3(focus.X + Offset.X, GlobalPosition.Y, focus.Z + Offset.Y);
    }
}
