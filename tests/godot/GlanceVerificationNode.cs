#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;

/// <summary>
/// Rides the bike, with real physics, into the two places where the road's solids could hold it: a gantry's base,
/// steering out against the wall into it, and the nose of a fork, ridden into just off its middle. In each, the bike is
/// let go of the steering once it is held or has reached the obstacle, and must then get past it at full throttle, in
/// both directions of travel; at the nose it must also keep most of its speed. See <c>src/driving/docs/gantries.md</c>
/// and <c>src/driving/docs/detours.md</c>.
/// </summary>
public partial class GlanceVerificationNode : Node
{
    /// <summary>How long the bike may take, once let go of the steering, to get past the obstacle.</summary>
    private const float PassWithin = 2f;

    /// <summary>How far past the obstacle the bike must get.</summary>
    private const float Past = 5f;

    /// <summary>
    /// The share of its speed a bike that rides straight into a fork's nose, just off its middle, must keep: it glances
    /// off rather than stopping against the walls' ends.
    /// </summary>
    private const float GlanceKeeps = 0.8f;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            var failures = new List<string>();
            foreach (var direction in new[] { TravelDirection.Right, TravelDirection.Left })
                await CheckDirection(direction, failures);
            Check(failures.Count == 0, "The bike was held:\n" + string.Join("\n", failures));
            GD.Print("GLANCE VERIFICATION PASSED: both directions, steering out into either gantry base, riding into the fork's nose either side of its middle.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task CheckDirection(TravelDirection direction, List<string> failures)
    {
        var scene = VerificationScene.Load("res://scenes/driving/driving.tscn").Instantiate<DrivingNode>();
        // No traffic: only the road's own solids are in the way.
        foreach (var name in new[] { "Traffic", "CarSpawner" })
        {
            var node = scene.GetNode(name);
            scene.RemoveChild(node);
            node.Free();
        }

        var bike = scene.GetNode<BikeNode>("Bike");
        var gantries = scene.GetNode<GantriesNode>("Gantries");
        DriveDto? prepared = null;
        // The drive opens with the road the bike starts on; the road through the first split comes straight after.
        scene.Prepared += dto => prepared = dto;
        scene.RouteChanged += dto => prepared = dto;
        AddChild(scene);
        await Frames(3);
        scene.OnDomainEvent(new DomainEventDto { Value = new InteractiveFiction.Driving.Events.DriveRequestedEvent(4000, Seed: 1, Direction: direction) });
        await Frames(3);
        var drive = prepared!.Value!;
        // The walls the bike rides into are built over the first frames.
        var highway = scene.GetNode<HighwayNode>("Highway");
        for (var frame = 0; frame < 60 && !highway.HasBuilt(drive.Revision); frame++)
            await Frames(1);
        if (!highway.HasBuilt(drive.Revision))
            throw new Exception($"The road through the first split is built within a second ({direction})");
        var layout = drive.Layout;
        try
        {
            // A gantry: steer out into its base on either side, along the wall.
            var gantry = GantryLayout.Place(drive, gantries.Settings!.ToGantrySettings() with { Seed = drive.SeedFor(DriveSeedPart.Gantries) }).First();
            var trunk = drive.Network.Sections[gantry.Section];
            var at = trunk.Frame.T(gantry.Distance);
            foreach (var side in new[] { 1, -1 })
            {
                var start = drive.Network.At(trunk.Id, at - 25, trunk.LaneOffset(layout, side > 0 ? trunk.Lanes - 1 : 0));
                var result = await Ride(bike, drive, start, side > 0 ? "Up" : "Down", trunk.PathStart + at);
                Report($"gantry base, steering {(side > 0 ? "up" : "down")} into it ({direction})", result, failures);
            }

            // A fork: ride straight at its nose, just off its middle on either side.
            var fork = drive.Network.OpenFork!;
            var parent = drive.Network.Sections[fork.Parent];
            var nose = drive.Network.Pieces.Single(piece => piece.Frame == fork.Zone).Elements.OfType<NoseElement>().SingleOrDefault();
            var noseAt = nose?.At ?? fork.ZoneNose;
            foreach (var side in new[] { 1, -1 })
            {
                var start = drive.Network.Locate(fork.Zone.PointAt(noseAt - 6, side * 0.15f));
                var result = await Ride(bike, drive, start, null, parent.PathEnd + noseAt);
                Report($"fork nose, ridden into {(side > 0 ? "above" : "below")} its middle ({direction})", result, failures, GlanceKeeps);
            }
        }
        finally
        {
            scene.QueueFree();
            await Frames(3);
        }
    }

    private static void Report(string what, RideResult result, List<string> failures, float keeps = 0)
    {
        var line = $"{what}: let go {result.LetGo:F2} m before it, " +
                   (result.Passed is { } t ? $"past it {t:F2} s later" : $"not past it {PassWithin} s later ({result.Reached:F2} m before it)") +
                   $", slowest {result.Slowest * 3.6f:F0} of {result.Start * 3.6f:F0} km/h{(result.Touched ? "" : ", never touched anything")}";
        GD.Print(line);
        if (!result.Touched)
            failures.Add($"{line}; it never touched anything, so nothing was checked");
        else if (result.Passed is null || result.Slowest < keeps * result.Start)
            failures.Add(line);
    }

    private readonly record struct RideResult(float Start, float LetGo, float? Passed, float Reached, float Slowest, bool Touched);

    /// <summary>
    /// Rides from <paramref name="start"/> at full throttle, steering <paramref name="steer"/>, if any, until the bike is
    /// held or reaches <paramref name="obstacle"/> (a path distance), then straight on.
    /// </summary>
    private async Task<RideResult> Ride(BikeNode bike, Drive drive, RoutePoint start, string? steer, float obstacle)
    {
        var path = start.Path;
        var speed = 0f;
        void OnMoved(Vector3 _, float distance) => path = distance;
        void OnSpeed(float value) => speed = value;
        bike.Moved += OnMoved;
        bike.SpeedChanged += OnSpeed;
        var throttle = drive.Direction == TravelDirection.Right ? "Right" : "Left";
        bike.OnPrepared(new DriveDto { Value = drive with { Start = start } });
        Input.ActionPress(throttle);
        if (steer is not null)
            Input.ActionPress(steer);
        var touched = false;
        var startSpeed = speed;
        var slowest = speed;
        try
        {
            // Steer in until held: no headway over a quarter of a second, or at the obstacle.
            var history = new Queue<float>();
            for (var frame = 0; frame < 600 && path < obstacle; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                touched |= bike.GetSlideCollisionCount() > 0;
                slowest = MathF.Min(slowest, speed);
                history.Enqueue(path);
                if (history.Count > 15 && path - history.Dequeue() < 0.5f)
                    break;
            }

            var letGo = obstacle - path;
            if (steer is not null)
                Input.ActionRelease(steer);
            var frames = (int)(PassWithin * Engine.PhysicsTicksPerSecond);
            for (var frame = 1; frame <= frames; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                slowest = MathF.Min(slowest, speed);
                touched |= bike.GetSlideCollisionCount() > 0;
                if (path >= obstacle + Past)
                    return new RideResult(startSpeed, letGo, frame / (float)Engine.PhysicsTicksPerSecond, obstacle - path, slowest, touched);
            }

            return new RideResult(startSpeed, letGo, null, obstacle - path, slowest, touched);
        }
        finally
        {
            if (steer is not null)
                Input.ActionRelease(steer);
            Input.ActionRelease(throttle);
            bike.Moved -= OnMoved;
            bike.SpeedChanged -= OnSpeed;
        }
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; ++i)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
