#nullable enable

using Godot;

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// A still shot: a camera to place and frame in the editor (tick its Preview to look through it). Put it under the
/// <see cref="ShotReelNode"/>; it is captured as one image named after it.
/// </summary>
[Tool]
[GlobalClass]
public partial class ShotStillNode : Camera3D, IShot
{
    public string ShotName => Name;

    public int Frames => 1;

    public void Show(int frame) => MakeCurrent();
}
