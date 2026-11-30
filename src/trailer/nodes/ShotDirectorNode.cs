#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Trailer.Authoring;
using InteractiveFiction.Trailer.Dto;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// The root of the shot scene. It stages the <see cref="Shot"/> it is given: the road, the bike's ride up to the hero
/// point, the rider's turns and the traffic, and hands them to the parts of the scene. It restages whenever the shot or
/// anything in it changes, in the editor as well as in the running scene, at most once a frame.
/// </summary>
/// <remarks>
/// The hero point, where the bike is frozen, is always the origin, with the road heading along the journey's course
/// (+X riding right). Place the cameras around it.
/// </remarks>
[Tool]
[GlobalClass]
public partial class ShotDirectorNode : Node3D
{
    /// <summary>
    /// The road, in the running scene only. Connect it to <c>OnPrepared</c> of the game's highway, skyline and
    /// gantries; in the editor they do not run, and <see cref="PreviewedEventHandler"/> stands in for it.
    /// </summary>
    [Signal] public delegate void PreparedEventHandler(DriveDto drive);

    /// <summary>The road, in the editor only. Connect it to the road preview's <c>OnPreviewed</c>.</summary>
    [Signal] public delegate void PreviewedEventHandler(DriveDto drive);

    /// <summary>
    /// The staged shot, in the editor and the running scene. Connect it to <c>OnStaged</c> of the rider, the traffic and
    /// the reel.
    /// </summary>
    [Signal] public delegate void StagedEventHandler(ShotStageDto stage);

    private readonly List<Resource> _watched = [];
    private ShotResource? _shot;
    private bool _dirty = true;
    private int _generation;

    /// <summary>The shot to stage.</summary>
    [Export]
    public ShotResource? Shot
    {
        get => _shot;
        set
        {
            if (ReferenceEquals(_shot, value))
                return;
            _shot = value;
            Watch();
            _dirty = true;
            if (IsInsideTree())
                UpdateConfigurationWarnings();
        }
    }

    public override void _Ready()
    {
        Watch();
        _dirty = true;
    }

    public override void _ExitTree() => Unwatch();

    public override void _Process(double delta)
    {
        if (!_dirty)
            return;
        _dirty = false;
        Stage();
    }

    public override string[] _GetConfigurationWarnings() =>
        Shot is null ? ["Assign a ShotResource to stage; until then a straight default shot is staged."] : [];

    private void Stage()
    {
        var shot = Shot ?? new ShotResource();
        var driving = shot.ToDrivingSettings();
        var road = ShotRoad.Drive(driving, shot.ToRoadSettings());
        // The drive's seed is what the game's skyline, gantries and traffic seed themselves from.
        road = road with { Drive = road.Drive with { Generation = ++_generation, Seed = shot.Seed } };
        var ride = shot.ToRideSettings().Sanitized();
        var ticks = Mathf.Clamp(shot.TicksPerSecond, 30, 960);
        var poses = ShotRide.Poses(road, ride, 1f / ticks);
        var turns = ShotLean.Turns(poses, road.Frame, driving.Bike, ride.Speed, shot.ToLeanSettings());

        var drive = new DriveDto { Value = road.Drive };
        if (Engine.IsEditorHint())
            EmitSignal(SignalName.Previewed, drive);
        else
            EmitSignal(SignalName.Prepared, drive);

        EmitSignal(SignalName.Staged, new ShotStageDto
        {
            Generation = _generation,
            Drive = road,
            Ride = poses,
            Turns = turns,
            Speed = ride.Speed,
            TicksPerSecond = ticks,
            HoldTime = Mathf.Max(shot.HoldTime, 0),
            Traffic = shot.ToTrafficSettings(),
            TrafficSeed = shot.TrafficSeed >= 0 ? shot.TrafficSeed : road.Drive.SeedFor(DriveSeedPart.Traffic),
            CarPaints = shot.Cars.Where(car => car is not null)
                .Select(car => new ShotCarPaint(car.PaletteIndex, car.Color)).ToImmutableList(),
        });
    }

    /// <summary>
    /// Subscribes to the shot and every resource nested in it, since a nested resource's change never reaches its holder,
    /// and walks them again whenever one changes.
    /// </summary>
    private void Watch()
    {
        Unwatch();
        if (_shot is null)
            return;
        foreach (var resource in _shot.Nested().Prepend(_shot).Distinct())
        {
            resource.Changed += OnChanged;
            _watched.Add(resource);
        }
    }

    private void Unwatch()
    {
        foreach (var resource in _watched)
            if (IsInstanceValid(resource))
                resource.Changed -= OnChanged;
        _watched.Clear();
    }

    private void OnChanged()
    {
        _dirty = true;
        // A car added or a curve swapped in brings a resource to watch with it.
        Callable.From(Watch).CallDeferred();
    }
}
