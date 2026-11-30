using Godot;

namespace BlipsAndBlops.Util;

/// <summary>
/// A point in 3D that tells where it appears on screen, so 2D controls can follow it: connect
/// <see cref="ScreenPositionChangedEventHandler"/> to a <see cref="ScreenFollowerNode"/>'s
/// <see cref="ScreenFollowerNode.OnScreenPositionChanged"/>, and <see cref="OnScreenChangedEventHandler"/> to its
/// <c>set_visible</c>.
/// </summary>
/// <remarks>
/// Every frame it projects its global position through the viewport's current camera, and raises what changed. It is
/// off screen while it is behind the camera, while it is hidden in the tree, or while the viewport has no camera.
/// </remarks>
[GlobalClass]
public partial class ScreenAnchorNode : Node3D
{
    /// <summary>Where the anchor appears, in the viewport's coordinates.</summary>
    [Signal] public delegate void ScreenPositionChangedEventHandler(Vector2 position);

    /// <summary>Whether the anchor can be seen: in front of the camera and visible in the tree.</summary>
    [Signal] public delegate void OnScreenChangedEventHandler(bool onScreen);

    private Vector2? _position;
    private bool? _onScreen;

    public override void _Process(double delta)
    {
        var camera = GetViewport()?.GetCamera3D();
        var onScreen = camera is not null && IsVisibleInTree() && !camera.IsPositionBehind(GlobalPosition);
        if (onScreen && camera is not null)
        {
            var position = camera.UnprojectPosition(GlobalPosition);
            if (_position != position)
            {
                _position = position;
                EmitSignal(SignalName.ScreenPositionChanged, position);
            }
        }

        if (_onScreen != onScreen)
        {
            _onScreen = onScreen;
            EmitSignal(SignalName.OnScreenChanged, onScreen);
        }
    }
}
