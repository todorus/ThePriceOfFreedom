#nullable enable

using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;
using NVector2 = System.Numerics.Vector2;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Follows the bike from high to the side of the road, looking straight across it, so the highway runs across the
/// screen. It keeps the bike <see cref="CameraSettings.EdgeMargin"/> from the screen edge behind it
/// (<see cref="CameraFraming"/>), so the player sees far ahead and a little behind. Along the road it follows the bike
/// exactly; up and down the screen it follows the road, smoothly, halfway between the bike and the middle of the screen.
/// At a split it keeps between both branches until the bike is past the nose, then eases onto the branch it took.
/// After every placement it tells others how it frames the road with <see cref="FramedEventHandler"/>.
/// </summary>
[GlobalClass]
public partial class DrivingCameraNode : Camera3D
{
    private Drive? _drive;
    private float _roadZ;
    private RoutePoint _point;
    private bool _placed;
    private Vector2 _flow = Vector2.Left;

    /// <summary>
    /// How the camera frames the road, after every placement: where it is, its vertical field of view in degrees, and
    /// <paramref name="flow"/>, the direction, on screen and in pixels, that the road and everything standing on it
    /// move in as the camera follows the bike (a unit vector; screen down is +Y). Connect it to the motion blur's
    /// <c>OnCameraFramed</c>.
    /// </summary>
    [Signal] public delegate void FramedEventHandler(Transform3D transform, float fieldOfView, Vector2 flow);

    /// <summary>The drive to film. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;
        _drive = drive;
        _placed = false;
        _flow = new Vector2(-drive.Direction.Sign(), 0);
        KeepAspect = KeepAspectEnum.Height;
        Fov = drive.Settings.Camera.Sanitized().FieldOfView;
    }

    /// <summary>
    /// The drive, changed: the road built on past a fork. Connect the driving root's <c>RouteChanged</c> here; it may be
    /// deferred, and a version older than the one filmed is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is { } drive && drive.Updates(_drive))
            _drive = drive;
    }

    /// <summary>Where the bike is now. Connect the bike's <c>Moved</c> here.</summary>
    public void OnBikeMoved(Vector3 position, float distance)
    {
        if (_drive is not { } drive)
            return;

        var settings = drive.Settings.Camera.Sanitized();
        var size = GetViewport().GetVisibleRect().Size;
        var aspect = size.Y > 0 ? size.X / size.Y : 16f / 9;
        var lead = CameraFraming.Lead(settings, aspect, drive.Direction);

        // The road where the bike is, and where the middle of the screen is, so both stay in view through the bends.
        _point = drive.Network.Locate(new NVector2(position.X, position.Z), _placed ? _point : (RoutePoint?)null);
        var target = CameraFraming.RoadTarget(drive.Network, _point, lead, settings.ForkRelease);
        var wasPlaced = _placed;
        var before = GlobalPosition;
        _roadZ = _placed ? CameraFraming.Follow(_roadZ, target, settings.Smoothing, (float)GetPhysicsProcessDeltaTime()) : target;
        _placed = true;

        var focus = CameraFraming.Focus(position.X, _roadZ, settings, aspect, drive.Direction);
        var at = CameraFraming.Position(focus, settings);
        GlobalPosition = new Vector3(at.X, at.Y, at.Z);
        LookAt(new Vector3(focus.X, 0, focus.Y), Vector3.Up);

        if (wasPlaced)
            Flow(new Vector3(focus.X, 0, focus.Y), GlobalPosition - before, drive.Direction);
        EmitSignal(SignalName.Framed, GlobalTransform, Fov, _flow);
    }

    /// <summary>
    /// Where the road at <paramref name="focus"/> moved on screen as the camera moved by <paramref name="moved"/>: the
    /// camera never turns, so a point standing still moves on screen as if it had moved by −<paramref name="moved"/>.
    /// The bike never reverses, so a move against the direction of travel is the bike being placed, not riding, and
    /// keeps the last flow, as does standing still.
    /// </summary>
    private void Flow(Vector3 focus, Vector3 moved, TravelDirection direction)
    {
        if (moved.X * direction.Sign() <= 1e-4f)
            return;
        var flow = UnprojectPosition(focus - moved) - UnprojectPosition(focus);
        if (flow.LengthSquared() > 1e-8f)
            _flow = flow.Normalized();
    }
}
