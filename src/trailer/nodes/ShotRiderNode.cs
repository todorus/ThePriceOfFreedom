#nullable enable

using Godot;
using InteractiveFiction.Trailer.Dto;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// Rides the bike up to the hero point and freezes it there. Put the game's bike (<c>scenes/driving/bike.tscn</c>) under
/// it, at its origin, and wire the bike's trail and lean to it instead of to the bike, whose own signals stay silent:
/// nothing hands the bike a drive.
/// </summary>
/// <remarks>
/// <para>
/// In the running scene it plays the staged ride (<see cref="OnStaged"/>) one step a physics tick, with the tick rate
/// raised to the ride's, so the trail is laid exactly the way the game lays it: every step it moves itself, and the bike
/// with it, and tells the trail (<see cref="MovedEventHandler"/>) and the lean (<see cref="SpeedChangedEventHandler"/>,
/// <see cref="TurnChangedEventHandler"/>), as the game's bike does. At the hero point it stops, so the trail is frozen,
/// and holds while the lean settles. Then it puts the tick rate back and says the shot is ready
/// (<see cref="SettledEventHandler"/>). Every connection may be deferred: the trail reads its own position, and nothing
/// moves before the next tick.
/// </para>
/// <para>
/// In the editor, where neither the trail nor the lean runs, it stands at the hero point, leaning by about as far as the
/// game's bike would settle; a <see cref="ShotRideLineNode"/> draws the ride along the road.
/// </para>
/// </remarks>
[Tool]
[GlobalClass]
public partial class ShotRiderNode : Node3D
{
    /// <summary>Where the bike is, after every step. Connect it to the bike's trail, <c>Bike/Trail.OnBikeMoved</c>.</summary>
    [Signal] public delegate void MovedEventHandler(Vector3 position, float distance);

    /// <summary>
    /// How fast the bike rides, after every step. Connect it to the bike's lean, <c>Bike/Lean.OnBikeSpeedChanged</c>, and
    /// to the motion blur's <c>OnBikeSpeedChanged</c>.
    /// </summary>
    [Signal] public delegate void SpeedChangedEventHandler(float speed);

    /// <summary>
    /// How far the rider turns the bike, −1 (right) to 1 (left), after every step. Connect it to the bike's lean,
    /// <c>Bike/Lean.OnBikeTurnChanged</c>.
    /// </summary>
    [Signal] public delegate void TurnChangedEventHandler(float turn);

    /// <summary>The bike is at the hero point and has settled: the shot is ready. Connect it to the reel's <c>OnSettled</c>.</summary>
    [Signal] public delegate void SettledEventHandler();

    private ShotStageDto? _stage;
    private int _step;
    private double _held;
    private bool _riding;
    private int _ticks;

    /// <summary>Whether the editor leans the bike as the game would settle it.</summary>
    [Export] public bool PreviewLean { get; set; } = true;

    /// <summary>The shot to ride. Connect the shot root's <c>Staged</c> here.</summary>
    public void OnStaged(ShotStageDto stage)
    {
        if (stage.Hero is not { } hero || (_stage is { } current && stage.Generation <= current.Generation))
            return;
        _stage = stage;

        if (Engine.IsEditorHint())
        {
            var lean = PreviewLean && !stage.Turns.IsEmpty ? ShotLean.PreviewAngle(stage.Turns[^1], stage.Speed) : 0;
            GlobalTransform = Pose(hero, lean);
            return;
        }

        Restore();
        _ticks = Engine.PhysicsTicksPerSecond;
        Engine.PhysicsTicksPerSecond = stage.TicksPerSecond;
        _step = 0;
        _held = 0;
        _riding = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_riding || _stage is not { } stage)
            return;

        if (_step < stage.Ride.Count)
        {
            var pose = stage.Ride[_step];
            GlobalTransform = Pose(pose, 0);
            EmitSignal(SignalName.Moved, GlobalPosition, pose.T);
            EmitSignal(SignalName.SpeedChanged, stage.Speed);
            EmitSignal(SignalName.TurnChanged, _step < stage.Turns.Count ? stage.Turns[_step] : 0f);
            _step++;
            return;
        }

        _held += delta;
        if (_held < stage.HoldTime)
            return;
        _riding = false;
        Restore();
        var turn = stage.Turns.IsEmpty ? 0 : stage.Turns[^1];
        GD.Print($"{Name}: at the hero point, turning {turn:0.00} at {stage.Speed * 3.6f:0} km/h; with the game's "
            + $"default lean settings the bike leans {Mathf.RadToDeg(ShotLean.PreviewAngle(turn, stage.Speed)):0.0}° "
            + "to the rider's left (tune it on Bike/Lean).");
        EmitSignal(SignalName.Settled);
    }

    public override void _ExitTree() => Restore();

    /// <summary>Puts the physics tick rate back as it was before the ride.</summary>
    private void Restore()
    {
        if (_ticks <= 0)
            return;
        Engine.PhysicsTicksPerSecond = _ticks;
        _ticks = 0;
    }

    /// <summary>
    /// The bike at <paramref name="pose"/>, on the road, facing its heading (its front is −Z), rolled about its own
    /// front-to-back axis by <paramref name="lean"/> radians, positive to the rider's left, as the game's lean rolls it.
    /// </summary>
    private static Transform3D Pose(RidePose pose, float lean)
    {
        var facing = Basis.LookingAt(new Vector3(pose.Heading.X, 0, pose.Heading.Y), Vector3.Up);
        return new Transform3D(facing * new Basis(Vector3.Back, lean), new Vector3(pose.Position.X, 0, pose.Position.Y));
    }
}
