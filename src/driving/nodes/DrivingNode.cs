#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using NVector2 = System.Numerics.Vector2;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The root of the driving scene, and the owner of the drive. When it is asked for a drive
/// (<see cref="DriveRequestedEvent"/>, the argument of the scene change that opens it) it first picks the drive's seed:
/// the one asked for, or a fresh one, so every drive is a new one. Then it generates the drive, its route and the road up
/// to the first split, from <see cref="Settings"/>, the distance and the number of forks asked for, and that seed,
/// publishes it with <see cref="DriveStartedEvent"/>, and hands it to the parts of the scene with
/// <see cref="PreparedEventHandler"/>. The seed never changes the distance or the forks. Every part
/// that lays something out along the drive, such as the traffic, the gantries and the skyline, takes its own seed from
/// the drive's (<see cref="Drive.SeedFor"/>). While the bike rides towards a split, it works out off the main
/// thread what the drive becomes on either side of it (<see cref="Drive.Outcomes"/>), and hands that work on with the
/// drive (<see cref="DriveDto.Outcomes"/>) so the parts of the scene can work out theirs ahead too. It follows the bike
/// (<see cref="OnBikeMoved"/>): once the bike has taken a fork for good, it takes the outcome of that side, with the road
/// built on from there and the road far behind dropped, publishes <see cref="ForkTakenEvent"/> and hands the changed
/// drive on with <see cref="RouteChangedEventHandler"/>.
/// </summary>
/// <remarks>
/// Played on its own (F6) there is no event bus to ask it, so it drives <see cref="StandaloneDistance"/>, against
/// <see cref="StandaloneTimeLimit"/>, with <see cref="StandaloneForks"/> forks, from <see cref="StandaloneSeed"/>, in
/// <see cref="StandaloneDirection"/>. Otherwise the request brings the direction (<see cref="DriveRequestedEvent.Direction"/>),
/// which a mission sets with its <c>right</c> argument.
/// </remarks>
[GlobalClass]
public partial class DrivingNode : Node3D, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>
    /// The drive to play, as the bike starts it (<see cref="Drive.Opening"/>): only the road it starts on. The road
    /// through the first split comes straight after, with <see cref="RouteChangedEventHandler"/>, as when the bike takes
    /// a fork. Connect it to <c>OnPrepared</c> of the highway, the gantries, the bike, the car spawner, the camera, the
    /// skyline, the remaining distance, the arrival and the lane guide.
    /// </summary>
    [Signal] public delegate void PreparedEventHandler(DriveDto drive);

    /// <summary>
    /// The drive, changed: the road through the first split, straight after <see cref="PreparedEventHandler"/>; or the
    /// bike took a fork and the road was built on, and the road far behind it was dropped. It is
    /// the same drive (<see cref="Drive.Generation"/>) at a newer <see cref="Drive.Revision"/>; a part ignores a version
    /// older than the one it has. Connect it to <c>OnRouteChanged</c> of every part connected to <c>Prepared</c>.
    /// </summary>
    [Signal] public delegate void RouteChangedEventHandler(DriveDto drive);

    /// <summary>
    /// Whether the screen is mirrored: <c>true</c> on a drive to screen left, <c>false</c> on one to the right. Raised
    /// for every drive, just before <see cref="PreparedEventHandler"/>, so the HUD can swap sides. Connect it to
    /// <c>OnMirroredChanged</c> of the speedometer and the input instructions; it may be deferred.
    /// </summary>
    [Signal] public delegate void MirroredChangedEventHandler(bool mirrored);

    /// <summary>How far behind the bike the road is kept; further back it is dropped once the bike takes a fork.</summary>
    private const float KeepBehind = 400f;

    /// <summary>
    /// A frame longer than this many physics steps is a hitch, and is published as a <see cref="FrameHitchEvent"/>; so
    /// is any frame that ran more than one physics step.
    /// </summary>
    private const double HitchSteps = 2;

    private Drive? _drive;
    private Task<(ForkOutcomes? Outcomes, double Ms)>? _outcomes;
    private bool _waited;
    private RoutePoint _bike;
    private int _generation;
    private ulong _frameUsec;
    private ulong _physicsFrames;
    private TimeSpan _gcPause;
    private int _gcGen2;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>How the highway, the bike, the camera and the arrival are set up.</summary>
    [Export] public DrivingResource? Settings { get; set; }

    /// <summary>Which way the journey, and all traffic, runs across the screen when the scene is played on its own.</summary>
    [Export] public TravelDirection StandaloneDirection { get; set; } = TravelDirection.Right;

    /// <summary>How far the drive goes when the scene is played on its own, with no one to ask for a drive.</summary>
    [Export(PropertyHint.Range, "100,20000,10,or_greater,suffix:m")]
    public float StandaloneDistance { get; set; } = 3000f;

    /// <summary>How many times the route splits when the scene is played on its own.</summary>
    [Export(PropertyHint.Range, "0,20,1,or_greater")]
    public int StandaloneForks { get; set; } = 2;

    /// <summary>
    /// The time limit of the drive when the scene is played on its own, in seconds; 0 for none. Lets the countdown be
    /// tried out without a mission.
    /// </summary>
    [Export(PropertyHint.Range, "0,3600,1,or_greater,suffix:s")]
    public float StandaloneTimeLimit { get; set; }

    /// <summary>
    /// The seed of the drive when the scene is played on its own; 0 rolls a fresh one every time. Set it to play a drive
    /// again, such as one a <see cref="DriveStartedEvent"/> in telemetry names.
    /// </summary>
    [Export] public int StandaloneSeed { get; set; }

    public override void _Ready()
    {
        if (Settings is null)
            GD.PushWarning($"{Name}: no DrivingResource assigned; driving with the default settings.");

        // The tree's own scene: played on its own, so no event bus will ever ask for a drive.
        if (GetTree().CurrentScene == this)
            Prepare(
                StandaloneDistance,
                StandaloneForks,
                StandaloneTimeLimit > 0 ? TimeSpan.FromSeconds(StandaloneTimeLimit) : (TimeSpan?)null,
                StandaloneSeed != 0 ? StandaloneSeed : null,
                StandaloneDirection);
    }

    /// <summary>Starts the drive asked for with a <see cref="DriveRequestedEvent"/>.</summary>
    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is DriveRequestedEvent requested)
            Prepare(requested.Distance, requested.Forks, requested.TimeLimit, requested.Seed, requested.Direction);
    }

    private void Prepare(float distance, int forks, TimeSpan? timeLimit, int? seed, TravelDirection direction)
    {
        if (!float.IsFinite(distance) || distance <= 0)
        {
            GD.PushWarning($"{Name}: a drive of {distance} m is no drive; ignoring the request.");
            return;
        }

        var settings = Settings?.ToDrivingSettings() ?? DrivingSettings.Default;
        if (timeLimit is { } limit && limit <= TimeSpan.Zero)
        {
            GD.PushWarning($"{Name}: a time limit of {limit.TotalSeconds} s is no time limit; driving without one.");
            timeLimit = null;
        }

        if (forks < 0)
        {
            GD.PushWarning($"{Name}: {forks} forks is no number of forks; driving without any.");
            forks = 0;
        }

        // The seed comes first: everything the drive lays out that it is not asked for, from how its road weaves to its
        // traffic, follows from it. The distance and the forks are what it is asked for.
        var driveSeed = seed ?? Random.Shared.Next();
        var generation = ++_generation;
        var drive = Drive.Generate(settings, direction, distance, forks, driveSeed) with { Generation = generation, TimeLimit = timeLimit };
        var planned = drive.Progress.Plan.Splits.Count;
        if (planned != forks)
            GD.PushWarning($"{Name}: asked for {forks} forks, but a highway of {drive.Layout.LaneCount} lanes cannot split; driving straight.");
        GD.Print($"{Name}: drive {generation} of {distance} m with {planned} forks from seed {driveSeed}, to the {direction}.");
        EmitDomainEvent?.Invoke(new DomainEventDto
        {
            Value = new DriveStartedEvent(driveSeed, distance, planned, generation, direction),
        });

        _drive = drive;
        _bike = drive.Start;
        // The scene shows the road the bike starts on at once, and takes in the road through the first split the way
        // it does when the bike takes a fork: over the first frames, while the bike pulls away. So the first fork costs
        // what any other does.
        var opening = drive.Opening();
        EmitSignal(SignalName.MirroredChanged, direction == TravelDirection.Left);
        EmitSignal(SignalName.Prepared, new DriveDto { Value = opening });
        if (!ReferenceEquals(opening, drive))
            EmitSignal(SignalName.RouteChanged, new DriveDto { Value = drive, Outcomes = WorkOutOutcomes(drive) });
    }

    /// <summary>
    /// Starts working out, off the main thread, what <paramref name="drive"/> becomes on either side of its open split,
    /// so taking the fork costs nothing: the bike is still a split away.
    /// </summary>
    private Task<ForkOutcomes?> WorkOutOutcomes(Drive drive)
    {
        _waited = false;
        var timed = _outcomes = Task.Run(() =>
        {
            var watch = Stopwatch.StartNew();
            var outcomes = drive.Outcomes(KeepBehind);
            return (outcomes, watch.Elapsed.TotalMilliseconds);
        });
        return Untimed(timed);
    }

    /// <summary>The outcomes alone, without returning to the main thread for them.</summary>
    private static async Task<ForkOutcomes?> Untimed(Task<(ForkOutcomes? Outcomes, double Ms)> timed) =>
        (await timed.ConfigureAwait(false)).Outcomes;

    /// <summary>
    /// The drive once the bike takes <paramref name="side"/>, from the outcomes worked out ahead; none while they are
    /// still being worked out, and the bike rides on until they are.
    /// </summary>
    private (Drive Drive, ForkTaken Fork)? Outcome(Drive drive, ForkSide side)
    {
        if (_outcomes is not { } outcomes)
            return drive.Outcomes(KeepBehind)?.For(side);
        if (!outcomes.IsCompleted)
        {
            if (!_waited)
                GD.Print($"{Name}: the bike is past the nose before the fork's outcomes are worked out; it rides on until they are.");
            _waited = true;
            return null;
        }

        if (outcomes.IsCompletedSuccessfully)
        {
            RouteChangeTiming.Publish(EmitDomainEvent, "Outcomes.Background", drive.Revision, outcomes.Result.Ms);
            return outcomes.Result.Outcomes?.For(side);
        }

        GD.PushError($"{Name}: working out the fork's outcomes failed, so it is worked out now: {outcomes.Exception}");
        return drive.Outcomes(KeepBehind)?.For(side);
    }

    /// <summary>
    /// Where the bike is. Connect the bike's <c>Moved</c> here. It may be deferred: the road is always built well past
    /// the next split, so the bike rides on road that exists until the change arrives.
    /// </summary>
    public void OnBikeMoved(Vector3 position, float distance)
    {
        if (_drive is not { } drive)
            return;

        _bike = drive.Network.Locate(new NVector2(position.X, position.Z), _bike);
        if (drive.Committed(_bike) is not { } side)
            return;
        var watch = Stopwatch.StartNew();
        if (Outcome(drive, side) is not var (changed, fork))
            return;

        RouteChangeTiming.Publish(EmitDomainEvent, "Take", changed.Revision, watch);
        _drive = changed;
        // Now the road is built on to the next split, start on its outcomes: the bike is a split away from them.
        var outcomes = WorkOutOutcomes(changed);
        EmitDomainEvent?.Invoke(new DomainEventDto
        {
            Value = new ForkTakenEvent(
                fork.SplitIndex, fork.DetourDepth, fork.Taken, fork.Correct, fork.AddedDistance, _bike.Path,
                changed.Remaining(_bike.Path)),
        });
        // With the scene's synchronous connections, this is every part of the scene taking in the changed road.
        watch.Restart();
        EmitSignal(SignalName.RouteChanged, new DriveDto { Value = changed, Outcomes = outcomes });
        RouteChangeTiming.Publish(EmitDomainEvent, "RouteChanged", changed.Revision, watch);
    }

    /// <summary>
    /// Watches for frames long enough to show (<see cref="FrameHitchEvent"/>), so telemetry can tell whether the drive
    /// hitches when the bike takes a fork, and by how much.
    /// </summary>
    public override void _Process(double delta)
    {
        var now = Godot.Time.GetTicksUsec();
        var physics = Engine.GetPhysicsFrames();
        var gcPause = GC.GetTotalPauseDuration();
        var gcGen2 = GC.CollectionCount(2);
        if (_frameUsec != 0 && _drive is { } drive)
        {
            var frameMs = (now - _frameUsec) / 1000.0;
            var steps = (int)(physics - _physicsFrames);
            var tickMs = 1000.0 / Math.Max(Engine.PhysicsTicksPerSecond, 1);
            if (steps > 1 || frameMs > HitchSteps * tickMs)
                EmitDomainEvent?.Invoke(new DomainEventDto
                {
                    Value = new FrameHitchEvent(
                        frameMs,
                        steps,
                        Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000,
                        Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000,
                        drive.Revision,
                        _bike.Path,
                        (gcPause - _gcPause).TotalMilliseconds,
                        gcGen2 - _gcGen2),
                });
        }

        _frameUsec = now;
        _physicsFrames = physics;
        _gcPause = gcPause;
        _gcGen2 = gcGen2;
    }

    public override void _Notification(int what)
    {
        // A pause is not a hitch: the first frame after it is not measured.
        if (what == NotificationUnpaused)
            _frameUsec = 0;
    }

    public override string[] _GetConfigurationWarnings()
    {
        var warnings = new List<string>();
        if (Settings is null)
            warnings.Add("Assign a DrivingResource to set up the drive with.");
        return warnings.ToArray();
    }
}
