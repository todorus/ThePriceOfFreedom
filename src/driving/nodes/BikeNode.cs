#nullable enable

using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;
using NVector2 = System.Numerics.Vector2;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The player's bike. Once handed its drive (<see cref="OnPrepared"/>) it starts in its lane, in line with the road,
/// and every physics tick reads the player's input, steps <see cref="Bike"/>, turns to its heading and moves. The whole
/// body turns, so its mesh and collision shape turn with it; leaning the mesh into a turn is left to a
/// <see cref="BikeLeanNode"/>. What it drives into stops it from going through: it slides along, and keeps only the
/// speed it actually made, so it has to accelerate again once it is free. It tells the scene where it is with
/// <see cref="MovedEventHandler"/>, how fast it goes with <see cref="SpeedChangedEventHandler"/>, how hard the rider
/// asks it to go with <see cref="ThrottleChangedEventHandler"/>, and how far the rider turns it with
/// <see cref="TurnChangedEventHandler"/>.
/// </summary>
/// <remarks>
/// Give it a capsule <c>CollisionShape3D</c> and a mesh lying along −Z, its front. The input actions are
/// <c>Left</c>, <c>Right</c>, <c>Up</c> and <c>Down</c>, and the controller's triggers: <c>Accelerate</c> (right) and
/// <c>Brake</c> (left), which speed up and slow down the bike whatever its direction of travel.
/// </remarks>
[GlobalClass]
public partial class BikeNode : CharacterBody3D
{
    private static readonly StringName Left = "Left";
    private static readonly StringName Right = "Right";
    private static readonly StringName Up = "Up";
    private static readonly StringName Down = "Down";
    private static readonly StringName Accelerate = "Accelerate";
    private static readonly StringName Brake = "Brake";

    private Drive? _drive;
    private BikeState _state = new(0, 0);
    private RoutePoint _point;

    /// <summary>
    /// Where the bike is, after every move, and its path distance: how far along the road it has ridden from where it
    /// started, whichever forks it took. Connect it to the traffic's, the camera's and the driving root's
    /// <c>OnBikeMoved</c>.
    /// </summary>
    [Signal] public delegate void MovedEventHandler(Vector3 position, float distance);

    /// <summary>
    /// How fast the bike goes, in metres per second, after every move. Connect it to the speedometer's
    /// <c>OnBikeSpeedChanged</c>.
    /// </summary>
    [Signal] public delegate void SpeedChangedEventHandler(float speed);

    /// <summary>
    /// How hard the rider asks the bike to go, from −1 (full brake) to 1 (full throttle), after every move. Connect it
    /// to the engine sound's <c>OnBikeThrottleChanged</c>.
    /// </summary>
    [Signal] public delegate void ThrottleChangedEventHandler(float throttle);

    /// <summary>
    /// How far the rider turns the bike, from −1 (fully to their right) to 1 (fully to their left), after every move.
    /// Connect it to the lean's <c>OnBikeTurnChanged</c>.
    /// </summary>
    [Signal] public delegate void TurnChangedEventHandler(float turn);

    public override void _Ready()
    {
        // The road is flat and nothing falls: every contact is a wall to slide along.
        MotionMode = MotionModeEnum.Floating;
    }

    /// <summary>The drive to ride. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;

        _drive = drive;
        _state = Bike.Start(drive.Settings.Bike);
        _point = drive.Start;
        var start = drive.Network.Sections[_point.Section].Frame.PointAt(_point.T, _point.Offset);
        GlobalPosition = new Vector3(start.X, 0, start.Y);
        Velocity = Vector3.Zero;
        Face(Heading(drive));
        EmitSignal(SignalName.Moved, GlobalPosition, _point.Path);
        EmitSignal(SignalName.SpeedChanged, _state.Speed);
        EmitSignal(SignalName.ThrottleChanged, 0f);
        EmitSignal(SignalName.TurnChanged, Bike.Turn(_state, drive.Direction, drive.Settings.Bike));
    }

    /// <summary>
    /// The drive, changed: the road built on past a fork. Connect the driving root's <c>RouteChanged</c> here; it may be
    /// deferred, and a version older than the one the bike rides is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is not { } drive || !drive.Updates(_drive))
            return;
        _drive = drive;
        _point = drive.Network.Sections.ContainsKey(_point.Section)
            ? drive.Network.Locate(new NVector2(GlobalPosition.X, GlobalPosition.Z), _point)
            : drive.Network.Locate(new NVector2(GlobalPosition.X, GlobalPosition.Z));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_drive is not { } drive)
            return;

        var input = new BikeInput(Input.GetAxis(Left, Right), Input.GetAxis(Down, Up), Input.GetAxis(Brake, Accelerate));
        var throttle = Bike.Throttle(input, drive.Direction);
        _state = Bike.Step(_state, input, drive.Direction, drive.Settings.Bike, (float)delta);

        var heading = Heading(drive);
        Face(heading);
        Velocity = new Vector3(heading.X, 0, heading.Y) * _state.Speed;
        MoveAndSlide();
        if (GetSlideCollisionCount() > 0)
        {
            var actual = GetRealVelocity();
            _state = Bike.Collide(_state, new NVector2(actual.X, actual.Z), heading);
        }

        GlobalPosition = GlobalPosition with { Y = 0 };
        _point = drive.Network.Locate(new NVector2(GlobalPosition.X, GlobalPosition.Z), _point);
        EmitSignal(SignalName.Moved, GlobalPosition, _point.Path);
        EmitSignal(SignalName.SpeedChanged, _state.Speed);
        EmitSignal(SignalName.ThrottleChanged, throttle);
        EmitSignal(SignalName.TurnChanged, Bike.Turn(_state, drive.Direction, drive.Settings.Bike));
    }

    private NVector2 Heading(Drive drive)
    {
        var tangent = drive.Network.Tangent(_point);
        return Bike.Heading(_state, tangent, HighwaySpine.Normal(tangent), drive.Direction);
    }

    private void Face(NVector2 heading) => GlobalBasis = Basis.LookingAt(new Vector3(heading.X, 0, heading.Y), Vector3.Up);
}
