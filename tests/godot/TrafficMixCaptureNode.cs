#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;
using DriveDto = InteractiveFiction.Driving.Dto.DriveDto;

/// <summary>
/// Shows the traffic's car types for a designer: every type of <c>CarSpawner.CarTypes</c> in the driving scene side by
/// side, then a ride down the driving scene's road seen through its own camera and from above. It saves them to the
/// folder given as <c>--out=&lt;folder&gt;</c> after <c>--</c> (default <c>/tmp/traffic-mix</c>), prints how many cars of
/// each type it saw against the share their weights ask for, and checks that every type drives in the traffic. It needs
/// a real renderer, not headless.
/// </summary>
public partial class TrafficMixCaptureNode : Node
{
    private const float BikeSpeed = 30f;
    private string _out = "/tmp/traffic-mix";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            foreach (var arg in OS.GetCmdlineUserArgs())
                if (arg.StartsWith("--out="))
                    _out = arg["--out=".Length..];
            DirAccess.MakeDirRecursiveAbsolute(_out);
            var scene = VerificationScene.Load("res://scenes/driving/driving.tscn");
            var types = scene.Instantiate<DrivingNode>();
            var carTypes = types.GetNode<CarSpawnerNode>("CarSpawner").CarTypes
                .Select(type => (Scene: type.Scene!, type.Weight)).ToArray();
            types.Free();
            await Lineup(carTypes.Select(type => type.Scene).ToArray());
            await Ride(scene, carTypes);
            GD.Print($"TRAFFIC MIX CAPTURE PASSED: saved to {_out}");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    /// <summary>Every car type side by side, front three-quarter view and rear three-quarter view.</summary>
    private async Task Lineup(PackedScene[] scenes)
    {
        var stage = new Node3D();
        AddChild(stage);
        stage.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.45f, 0.5f, 0.6f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.6f, 0.6f, 0.7f),
            },
        });
        stage.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0) });
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 60) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.27f, 0.3f) },
        });
        const float spacing = 4f;
        var colors = new[] { new Color(0.8f, 0.2f, 0.25f), new Color(0.2f, 0.45f, 0.85f) };
        for (var index = 0; index < scenes.Length; index++)
        {
            var car = scenes[index].Instantiate<CarNode>();
            car.Position = new Vector3((index - (scenes.Length - 1) / 2f) * spacing, 0, 0);
            stage.AddChild(car);
            car.SetPaint(colors[index % colors.Length]);
        }
        var camera = new Camera3D { Fov = 40 };
        stage.AddChild(camera);
        camera.MakeCurrent();
        var width = scenes.Length * spacing;
        foreach (var (name, eye) in new[]
                 {
                     ("front", new Vector3(width * 0.6f + 2, 3.2f, -width - 4)),
                     ("rear", new Vector3(-width * 0.6f - 2, 3.6f, width + 4)),
                 })
        {
            camera.LookAtFromPosition(eye, new Vector3(0, 0.7f, 0));
            await Save($"car-types-{name}");
        }
        RemoveChild(stage);
        stage.QueueFree();
        await Frames(2);
    }

    /// <summary>
    /// Rides the bike down the drive at about the traffic's speed, saving the game's view along the way and a view from
    /// above at the end, counting the cars of each type it meets.
    /// </summary>
    private async Task Ride(PackedScene packed, (PackedScene Scene, float Weight)[] types)
    {
        var scene = packed.Instantiate<DrivingNode>();
        var bike = scene.GetNode<BikeNode>("Bike");
        var spawner = scene.GetNode<CarSpawnerNode>("CarSpawner");
        DriveDto? prepared = null;
        scene.Prepared += dto => prepared = dto;
        AddChild(scene);
        await Frames(3);
        scene.OnDomainEvent(new DomainEventDto { Value = new DriveRequestedEvent(4000, Seed: 1) });
        await Frames(3);
        bike.SetPhysicsProcess(false);
        var drive = prepared!.Value!;
        var side = drive.Network.OpenFork?.Correct ?? ForkSide.Near;
        // Stay on the road the drive starts on: the first fork changes it.
        var end = MathF.Min((drive.Network.OpenFork?.Path ?? float.MaxValue) - 60, 900);

        var seen = new Dictionary<string, string>();
        void Count()
        {
            foreach (var car in spawner.GetChildren().OfType<CarNode>())
                seen[car.Name] = car.SceneFilePath;
        }

        var point = drive.Start;
        var shots = new[] { 0.35f, 0.7f, 1f }.Select(share => point.Path + (end - point.Path) * share).ToArray();
        var shot = 0;
        while (shot < shots.Length)
        {
            var step = BikeSpeed * (float)GetProcessDeltaTime();
            point = Advance(drive.Network, point, MathF.Max(step, 0.05f), side);
            await Move(bike, drive, point);
            Count();
            if (point.Path >= shots[shot])
                await Save($"drive-{++shot}");
        }

        var camera = new Camera3D { Fov = 50, Far = 4000 };
        scene.AddChild(camera);
        camera.LookAtFromPosition(bike.GlobalPosition + new Vector3(0, 70, 55), bike.GlobalPosition + new Vector3(0, 0, -10));
        camera.MakeCurrent();
        await Save("overview");

        var total = types.Sum(type => Math.Max(type.Weight, 0));
        GD.Print($"Met {seen.Count} cars:");
        foreach (var (typeScene, weight) in types)
        {
            var count = seen.Values.Count(path => path == typeScene.ResourcePath);
            GD.Print($"  {typeScene.ResourcePath}: {count} ({100f * count / Math.Max(seen.Count, 1):F0}%, weight {weight} asks for {100f * weight / total:F0}%)");
            Check(weight <= 0 || count > 0, $"{typeScene.ResourcePath} never drove in the traffic");
        }

        RemoveChild(scene);
        scene.QueueFree();
        await Frames(3);
    }

    private async Task Save(string name)
    {
        await Frames(3);
        var image = GetViewport().GetTexture().GetImage();
        image.SavePng($"{_out}/{name}.png");
        GD.Print($"Saved {name} ({image.GetWidth()}x{image.GetHeight()})");
    }

    private static RoutePoint Advance(RouteNetwork network, RoutePoint from, float step, ForkSide side)
    {
        var section = network.Sections[from.Section];
        var t = from.T + step;
        while (t > section.Length)
        {
            t -= section.Length;
            int? next = network.ForkAfter(section.Id) is { } fork
                ? fork.Branch(fork.Taken ?? side).Section
                : network.After(section.Id).Where(id => network.Sections[id].Role == SectionRole.Trunk).Cast<int?>().FirstOrDefault();
            if (next is not { } id || !network.Sections.ContainsKey(id))
                return network.At(section.Id, section.Length, 0);
            section = network.Sections[id];
        }

        return network.At(section.Id, t, 0);
    }

    private async Task Move(BikeNode bike, Drive drive, RoutePoint point)
    {
        // On the shoulder beside the slowest lane, so the traffic passes the bike rather than through it.
        var lane = drive.Layout.LaneOffset(0) - drive.Layout.LaneWidth * 0.8f * (drive.Layout.LaneOffset(0) < 0 ? 1 : -1);
        var at = drive.Network.Sections[point.Section].Frame.PointAt(point.T, point.Offset + lane);
        bike.GlobalPosition = new Vector3(at.X, 0, at.Y);
        bike.EmitSignal(BikeNode.SignalName.Moved, bike.GlobalPosition, point.Path);
        await Frames(1);
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; ++i)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
