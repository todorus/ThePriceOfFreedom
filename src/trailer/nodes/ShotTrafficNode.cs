#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;
using InteractiveFiction.Trailer.Dto;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// The cars of a shot: the game's own traffic around the hero point, filled in from <see cref="Settings"/>, without the
/// cars in the bike's way, and the cars placed by hand. As in the game, the traffic is a mix of <see cref="CarTypes"/>:
/// each car of the game's traffic is the type the game picks for it, and keeps the room the largest type needs. Cars are
/// painted from <see cref="CarColors"/> as the game paints its traffic. It keeps its children in line with the cars, in
/// the editor and in the running scene, and they are never saved with the scene.
/// </summary>
[Tool]
[GlobalClass]
public partial class ShotTrafficNode : Node3D
{
    private readonly List<(PackedScene Scene, CarNode Car)> _cars = [];
    private int _generation;

    /// <summary>
    /// The types of car the traffic is made of, each a scene and its share of the traffic: set as on the driving scene's
    /// car spawner. Entries without a valid scene, or with a weight of 0, are left out.
    /// </summary>
    [ExportCategory("Traffic")]
    [Export] public Godot.Collections.Array<CarTypeResource> CarTypes { get; set; } = [];

    /// <summary>How the game fills its lanes: the driving scene's traffic settings.</summary>
    [Export] public TrafficResource? Settings { get; set; }

    /// <summary>The palette, as on the driving scene's car spawner.</summary>
    [ExportCategory("Paint")]
    [Export]
    public Color[] CarColors { get; set; } =
    [
        new(0.8f, 0.2f, 0.25f), new(0.2f, 0.45f, 0.85f), new(0.9f, 0.75f, 0.2f),
        new(0.85f, 0.85f, 0.88f), new(0.25f, 0.7f, 0.45f), new(0.55f, 0.3f, 0.75f),
    ];

    /// <summary>The shot to fill in. Connect the shot root's <c>Staged</c> here.</summary>
    public void OnStaged(ShotStageDto stage)
    {
        if (stage.Drive is not { } drive || stage.Generation <= _generation)
            return;
        _generation = stage.Generation;
        var types = UsableTypes([]);
        if (types.Count == 0)
        {
            Sync([], [], stage);
            return;
        }

        // The traffic keeps every car the room the largest type needs, as the game's does.
        var size = types.Aggregate(Vector3.Zero, (envelope, type) => envelope.Max(type.Size));
        var traffic = (Settings?.ToTrafficSettings(size)
            ?? new TrafficSettings { CarWidth = size.X, CarHeight = size.Y, CarLength = size.Z }) with { Seed = stage.TrafficSeed };
        var mix = new TrafficCarMix(types.Select(type => type.Weight).ToImmutableArray());
        var cars = ShotTraffic.Place(
            drive, traffic, stage.Traffic, stage.Ride, new System.Numerics.Vector2(size.X, size.Z), mix);
        Sync(cars, types.Select(type => type.Scene).ToArray(), stage);
    }

    public override string[] _GetConfigurationWarnings()
    {
        var warnings = new List<string>();
        UsableTypes(warnings);
        if (Settings is null)
            warnings.Add("Assign the traffic settings to fill the lanes as the game does.");
        return warnings.ToArray();
    }

    public override void _ExitTree()
    {
        foreach (var (_, car) in _cars)
            if (IsInstanceValid(car))
                car.QueueFree();
        _cars.Clear();
    }

    private readonly record struct CarType(PackedScene Scene, float Weight, Vector3 Size);

    /// <summary>The car types that can be placed, with a warning for every entry that cannot, as the game's spawner has them.</summary>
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
            if (Bounds(type.Scene, out var size))
                usable.Add(new CarType(type.Scene!, type.Weight, size));
            else
                warnings.Add($"Car type {index}: assign a car scene with a CarNode root and a positive, finite BoxShape3D Bounds.");
        }
        if (usable.Count == 0)
            warnings.Add("Add a car type with a valid car scene and a weight above 0 to place cars.");
        return usable;
    }

    /// <summary>
    /// Keeps one child per car, in order: a child whose scene is the car's type is moved and repainted, any other is
    /// replaced, and the rest are removed.
    /// </summary>
    private void Sync(IReadOnlyList<ShotCar> cars, PackedScene[] scenes, ShotStageDto stage)
    {
        // The game's car scenes pick their materials at random as they enter the tree, from Godot's own generator.
        // Seeding it here makes a shot come out the same every time it is rendered.
        if (!Engine.IsEditorHint())
            GD.Seed((ulong)(uint)stage.TrafficSeed);
        var palette = CarColors.Length > 0 ? CarColors : [Colors.White];
        for (var i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            var scene = scenes[Mathf.Clamp(car.Type, 0, scenes.Length - 1)];
            var transform = new Transform3D(
                Basis.LookingAt(new Vector3(car.Forward.X, 0, car.Forward.Y), Vector3.Up),
                new Vector3(car.Position.X, 0, car.Position.Y));

            if (i < _cars.Count && !ReferenceEquals(_cars[i].Scene, scene))
                Remove(i);
            if (i >= _cars.Count || !ReferenceEquals(_cars[i].Scene, scene))
            {
                var instance = scene.Instantiate<CarNode>();
                instance.Name = $"Car{i}";
                instance.Transform = GlobalTransform.AffineInverse() * transform;
                // No owner: the cars are never saved with the scene.
                AddChild(instance);
                _cars.Insert(i, (scene, instance));
            }
            else
                _cars[i].Car.GlobalTransform = transform;

            _cars[i].Car.SetPaint(Paint(car, stage, palette));
        }

        while (_cars.Count > cars.Count)
            Remove(_cars.Count - 1);
    }

    private void Remove(int index)
    {
        var (_, car) = _cars[index];
        _cars.RemoveAt(index);
        RemoveChild(car);
        car.QueueFree();
    }

    private static Color Paint(ShotCar car, ShotStageDto stage, Color[] palette)
    {
        if (car.PaletteKey is { } key)
            return palette[(int)(key % (ulong)palette.Length)];
        if (car.Manual is { } index && index < stage.CarPaints.Count)
        {
            var paint = stage.CarPaints[index];
            return paint.PaletteIndex >= 0 ? palette[paint.PaletteIndex % palette.Length] : paint.Color;
        }

        return palette[0];
    }

    private static bool Bounds(PackedScene? scene, out Vector3 size)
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
}
