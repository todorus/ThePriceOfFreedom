#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using BlipsAndBlops.EventBus.Model;
using System.Linq;
using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>Owns traffic authoring and the scene instances that present the simulation's frames.</summary>
[Tool]
[GlobalClass]
public partial class CarSpawnerNode : Node3D, IDomainEventPublisher
{
    /// <summary>Publishes how long taking in a changed road took (<c>RouteChangeAppliedEvent</c>), as telemetry.</summary>
    public event Action<DomainEventDto>? EmitDomainEvent;

    private readonly Dictionary<TrafficCarId, CarNode> _cars = new();
    private long _generation;
    private long _sequence;
    private bool _configured;
    private Godot.Collections.Array<CarTypeResource> _carTypes = new();
    private CarTypeResource?[] _observed = [];
    private TrafficResource? _settings;
    private PackedScene[] _scenes = [];
    private TrafficCarMix _mix = new([]);

    /// <summary>
    /// The types of car the traffic is made of, each a scene and its share of the traffic relative to the others.
    /// Entries without a valid scene, or with a weight of 0, are left out.
    /// </summary>
    [ExportCategory("Traffic")]
    [Export]
    public Godot.Collections.Array<CarTypeResource> CarTypes
    {
        get => _carTypes;
        set
        {
            // Arrays are taken unconditionally: the Inspector may write back the same instance it was handed.
            _carTypes = value ?? new();
            Observe();
            if (IsInsideTree()) UpdateConfigurationWarnings();
        }
    }

    [Export]
    public TrafficResource? Settings
    {
        get => _settings;
        set { _settings = value; if (IsInsideTree()) UpdateConfigurationWarnings(); }
    }

    [ExportCategory("Paint")]
    [Export]
    public Color[] CarColors { get; set; } =
    [
        new(0.8f, 0.2f, 0.25f), new(0.2f, 0.45f, 0.85f), new(0.9f, 0.75f, 0.2f),
        new(0.85f, 0.85f, 0.88f), new(0.25f, 0.7f, 0.45f), new(0.55f, 0.3f, 0.75f),
    ];

    [Signal]
    public delegate void TrafficConfiguredEventHandler(TrafficConfigurationDto configuration);

    public override string[] _GetConfigurationWarnings()
    {
        if (Settings is null)
            return ["Assign traffic settings to enable traffic."];
        var warnings = new List<string>();
        UsableTypes(warnings);
        return warnings.ToArray();
    }

    private readonly record struct CarType(PackedScene Scene, float Weight, Vector3 Size);

    /// <summary>The car types that can be spawned, with a warning for every entry that cannot.</summary>
    private List<CarType> UsableTypes(List<string> warnings)
    {
        var usable = new List<CarType>();
        for (var index = 0; index < CarTypes.Count; index++)
        {
            if (CarTypes[index] is not { } type)
            {
                warnings.Add($"Car type {index} is empty: assign a CarTypeResource or remove the entry.");
                continue;
            }
            if (!(float.IsFinite(type.Weight) && type.Weight > 0))
                continue;
            if (TryBounds(type.Scene, out var size))
                usable.Add(new CarType(type.Scene!, type.Weight, size));
            else
                warnings.Add($"Car type {index}: assign a car scene with a CarNode root and a positive, finite BoxShape3D Bounds.");
        }
        if (usable.Count == 0)
            warnings.Add("Add a car type with a valid car scene and a weight above 0 to enable traffic.");
        return usable;
    }

    private static bool TryBounds(PackedScene? scene, out Vector3 size)
    {
        size = Vector3.Zero;
        if (scene is null || !scene.CanInstantiate())
            return false;
        var instance = scene.Instantiate();
        try
        {
            if (instance is not CarNode { Bounds: { } bounds })
                return false;
            size = bounds.Size;
            return size.IsFinite() && size.X > 0 && size.Y > 0 && size.Z > 0;
        }
        finally { instance.Free(); }
    }

    /// <summary>Follow every car type's edits, so the warnings stay current in the editor.</summary>
    private void Observe()
    {
        foreach (var type in _observed)
            if (type is not null && IsInstanceValid(type))
                type.Changed -= OnCarTypeChanged;
        _observed = CarTypes.ToArray();
        foreach (var type in _observed)
            if (type is not null)
                type.Changed += OnCarTypeChanged;
    }

    private void OnCarTypeChanged()
    {
        if (IsInsideTree()) UpdateConfigurationWarnings();
    }

    private Drive? _drive;
    private TrafficSettings? _traffic;

    public void OnPrepared(DriveDto dto)
    {
        ++_generation;
        _sequence = 0;
        _configured = false;
        ClearCars();

        TrafficRoad? road = null;
        _drive = dto.Value;
        _traffic = null;
        _scenes = [];
        _mix = new TrafficCarMix([]);
        var warnings = new List<string>();
        var types = Settings is null ? [] : UsableTypes(warnings);
        if (dto.Value is { } drive && Settings is { } settings && types.Count > 0)
        {
            // The traffic keeps every car the room the largest type needs.
            var size = types.Aggregate(Vector3.Zero, (envelope, type) => envelope.Max(type.Size));
            _traffic = (settings.ToTrafficSettings(size) with { Seed = drive.SeedFor(DriveSeedPart.Traffic) }).Sanitized();
            _scenes = types.Select(type => type.Scene).ToArray();
            _mix = new TrafficCarMix(types.Select(type => type.Weight).ToImmutableArray());
            road = TrafficRoad.On(_traffic, drive);
            _configured = true;
        }
        else if (Settings is null)
            warnings.Add("Assign traffic settings to enable traffic.");
        foreach (var warning in warnings)
            GD.PushWarning(warning);

        EmitSignal(SignalName.TrafficConfigured, new TrafficConfigurationDto
        {
            Generation = _generation,
            Revision = dto.Value?.Revision ?? 0,
            Drive = dto.Value,
            Road = road,
        });
    }

    /// <summary>
    /// The drive, changed: its road built on past a fork. The traffic carries on, on the new road. Connect the driving
    /// root's <c>RouteChanged</c> here; it may be deferred, and a version older than the one the traffic drives on is
    /// ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (!_configured || _traffic is not { } traffic || dto.Value is not { } drive || !drive.Updates(_drive))
            return;
        _drive = drive;
        var watch = Stopwatch.StartNew();
        var road = TrafficRoad.On(traffic, drive);
        RouteChangeTiming.Publish(EmitDomainEvent, "Traffic.Road", drive.Revision, watch);
        EmitSignal(SignalName.TrafficConfigured, new TrafficConfigurationDto
        {
            Generation = _generation,
            Revision = drive.Revision,
            Drive = drive,
            Road = road,
        });
    }

    public void OnTrafficFrame(TrafficFrameDto frame)
    {
        if (!_configured || frame.Generation != _generation || frame.Sequence <= _sequence)
            return;
        _sequence = frame.Sequence;
        var present = frame.Cars.Select(car => car.Id).ToHashSet();
        foreach (var gone in _cars.Keys.Where(id => !present.Contains(id)).ToArray())
        {
            Retire(_cars[gone]);
            _cars.Remove(gone);
        }
        foreach (var placement in frame.Cars)
        {
            if (_cars.TryGetValue(placement.Id, out var car))
                car.GlobalTransform = placement.Transform;
            else
            {
                car = _scenes[_mix.Pick(placement.Id, _traffic!.Seed) ?? 0].Instantiate<CarNode>();
                car.Name = $"Car{placement.Id.Lane}_{placement.Id.Slot}";
                // Place before entering the tree, avoiding a sweep from the origin.
                car.Transform = GlobalTransform.AffineInverse() * placement.Transform;
                AddChild(car);
                var colors = CarColors.Length > 0 ? CarColors : [Colors.White];
                var id = placement.Id;
                car.SetPaint(colors[(int)((ulong)(id.Slot * 7919 + id.Lane * 104729) % (ulong)colors.Length)]);
                _cars.Add(id, car);
            }
        }
    }

    private void ClearCars()
    {
        foreach (var car in _cars.Values)
            Retire(car);
        _cars.Clear();
    }

    private void Retire(CarNode car)
    {
        // Remove immediately so deferred deletion cannot leave old colliders in a new generation.
        RemoveChild(car);
        car.QueueFree();
    }
}
