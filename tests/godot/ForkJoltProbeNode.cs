#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;

/// <summary>
/// Measures what happens when the bike takes a fork, to find the cause of the jolt testers see there. It rides the real
/// driving scene, with real physics and at full throttle, in one lane through several forks, and records every rendered
/// frame (wall time and physics steps), every physics step of the camera, and the <see cref="RouteChangeAppliedEvent"/>,
/// <see cref="FrameHitchEvent"/> and <see cref="ForkTakenEvent"/> the scene publishes. It rides the scene as it is, and
/// again with one cause taken away at a time:
/// <list type="bullet">
/// <item><b>full</b>: the scene as it is.</item>
/// <item><b>no-rebuild</b>: the drive is still built on, but the highway, skyline, gantries, traffic and nav display are not
/// handed the changed road, so the scene does not rebuild them.</item>
/// <item><b>release 0 / 200</b>: no rebuild, and the camera's <c>ForkRelease</c> at 0 m (a step) or 200 m, against the
/// 40 m it is set to, to see what the camera's ease onto the branch does on its own.</item>
/// </list>
/// It is a probe, not a test: it prints its findings and writes every frame to CSV under <c>user://fork-jolt-probe/</c>,
/// and fails only if it cannot ride.
/// </summary>
public partial class ForkJoltProbeNode : Node
{
    private const int Forks = 3;
    private const double RideSeconds = 90;
    /// <summary>How long after a fork is taken counts as "at the fork".</summary>
    private const double Window = 1.0;

    private readonly StringBuilder _report = new();

    public override async void _Ready()
    {
        try
        {
            Print($"Fork jolt probe: physics at {Engine.PhysicsTicksPerSecond} Hz, at most {Engine.MaxPhysicsStepsPerFrame} steps a frame, renderer '{RenderingServer.GetCurrentRenderingDriverName()}'.");
            await Ride("full", TravelDirection.Right, 0, rebuild: true, release: null);
            await Ride("full", TravelDirection.Left, 3, rebuild: true, release: null);
            await Ride("no-rebuild", TravelDirection.Right, 0, rebuild: false, release: null);
            await Ride("release-0", TravelDirection.Right, 0, rebuild: false, release: 0);
            await Ride("release-200", TravelDirection.Right, 0, rebuild: false, release: 200);
            var dir = ProjectSettings.GlobalizePath("user://fork-jolt-probe");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "report.txt"), _report.ToString());
            GD.Print($"FORK JOLT PROBE DONE: per-frame CSVs and report.txt in {dir}");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private void Print(string line)
    {
        GD.Print(line);
        _report.AppendLine(line);
    }

    private sealed record Frame(int Index, ulong Usec, double Ms, int Steps, float CameraX, float CameraZ, float Path, double GcMs, int Gen0, int Gen1, int Gen2);
    private sealed record Step(ulong PhysicsFrame, ulong Usec, float Z, float X, float Path);
    private sealed record Published(ulong Usec, ulong PhysicsFrame, IDomainEvent Event);

    private async Task Ride(string name, TravelDirection direction, int lane, bool rebuild, float? release)
    {
        var scene = VerificationScene.Load("res://scenes/driving/driving.tscn").Instantiate<DrivingNode>();
        var settings = (DrivingResource)(scene.Settings ?? new DrivingResource()).Duplicate();
        settings.StartLane = lane;
        if (release is { } metres)
            settings.ForkRelease = metres;
        scene.Settings = settings;

        var bike = scene.GetNode<BikeNode>("Bike");
        var camera = scene.GetNode<DrivingCameraNode>("Camera");
        // Ride one lane through every fork, whatever is in it: the bike follows the road, and touches nothing.
        bike.CollisionMask = 0;

        var published = new List<Published>();
        void Record(DomainEventDto dto) => published.Add(new Published(Godot.Time.GetTicksUsec(), Engine.GetPhysicsFrames(), dto.Value));
        foreach (var publisher in new Node[] { scene }.Concat(scene.FindChildren("*", "", true, false)).OfType<IDomainEventPublisher>())
            publisher.EmitDomainEvent += Record;

        if (!rebuild)
            foreach (var target in new[] { "Highway", "Gantries", "CarSpawner", "Skyline", "Navigation" })
                scene.Disconnect(DrivingNode.SignalName.RouteChanged, new Callable(scene.GetNode(target), "OnRouteChanged"));

        var steps = new List<Step>();
        var path = 0f;
        var speed = 0f;
        bike.Moved += (_, distance) => path = distance;
        bike.SpeedChanged += value => speed = value;
        camera.Framed += (transform, _, _) =>
            steps.Add(new Step(Engine.GetPhysicsFrames(), Godot.Time.GetTicksUsec(), transform.Origin.Z, transform.Origin.X, path));

        AddChild(scene);
        await Frames(3);
        // How long preparing the drive holds the scene up: everything that happens before its first frame.
        var prepareWatch = System.Diagnostics.Stopwatch.StartNew();
        scene.OnDomainEvent(new DomainEventDto { Value = new DriveRequestedEvent(12000, Seed: 1, Direction: direction) });
        var prepareMs = prepareWatch.Elapsed.TotalMilliseconds;
        await Frames(3);

        var throttle = direction == TravelDirection.Right ? "Right" : "Left";
        Input.ActionPress(throttle);
        var frames = new List<Frame>();
        try
        {
            var start = Godot.Time.GetTicksUsec();
            var last = start;
            var lastPhysics = Engine.GetPhysicsFrames();
            var lastGc = GC.GetTotalPauseDuration();
            var (gen0, gen1, gen2) = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            while (published.Count(p => p.Event is ForkTakenEvent) < Forks && (Godot.Time.GetTicksUsec() - start) / 1e6 < RideSeconds)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var now = Godot.Time.GetTicksUsec();
                var physics = Engine.GetPhysicsFrames();
                var gc = GC.GetTotalPauseDuration();
                frames.Add(new Frame(frames.Count, now, (now - last) / 1000.0, (int)(physics - lastPhysics),
                    camera.GlobalPosition.X, camera.GlobalPosition.Z, path, (gc - lastGc).TotalMilliseconds,
                    GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2));
                last = now;
                lastPhysics = physics;
                lastGc = gc;
                (gen0, gen1, gen2) = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            }
            // A little further, so the last fork's window is complete.
            var end = Godot.Time.GetTicksUsec() + (ulong)(Window * 1.5e6);
            while (Godot.Time.GetTicksUsec() < end)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var now = Godot.Time.GetTicksUsec();
                var physics = Engine.GetPhysicsFrames();
                var gc = GC.GetTotalPauseDuration();
                frames.Add(new Frame(frames.Count, now, (now - last) / 1000.0, (int)(physics - lastPhysics),
                    camera.GlobalPosition.X, camera.GlobalPosition.Z, path, (gc - lastGc).TotalMilliseconds,
                    GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2));
                last = now;
                lastPhysics = physics;
                lastGc = gc;
                (gen0, gen1, gen2) = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            }
        }
        finally
        {
            Input.ActionRelease(throttle);
            RemoveChild(scene);
            scene.QueueFree();
            await Frames(3);
        }

        var forks = published.Where(p => p.Event is ForkTakenEvent).ToList();
        if (forks.Count == 0)
            throw new Exception($"{name} {direction}: the bike took no fork (rode to {path:F0} m at {speed * 3.6f:F0} km/h)");
        Report(name, direction, lane, rebuild, settings.ForkRelease, frames, steps, published, forks);
        var opening = frames.Where(f => (f.Usec - frames[0].Usec) / 1e6 <= 2).ToList();
        Print($"Start: preparing the drive took {prepareMs:F1} ms; in the first 2 s, longest frame {opening.Select(f => f.Ms).DefaultIfEmpty().Max():F1} ms, most steps in one frame {opening.Select(f => f.Steps).DefaultIfEmpty().Max()}");
        WriteCsv($"{name}-{direction}", frames, steps, published);
    }

    private void Report(
        string name, TravelDirection direction, int lane, bool rebuild, float release,
        List<Frame> frames, List<Step> steps, List<Published> published, List<Published> forks)
    {
        Print("");
        Print($"=== {name}, travelling {direction}, lane {lane}, rebuild {(rebuild ? "on" : "off")}, ForkRelease {release} m ===");
        var tickMs = 1000.0 / Engine.PhysicsTicksPerSecond;
        bool AtFork(ulong usec) => forks.Any(f => usec >= f.Usec && (usec - f.Usec) / 1e6 <= Window);
        // Leave out the first two seconds: the scene settling and the bike pulling away.
        var settled = frames.Where(f => (f.Usec - frames[0].Usec) / 1e6 > 2).ToList();
        var elsewhere = settled.Where(f => !AtFork(f.Usec)).ToList();
        Print($"Away from forks: {elsewhere.Count} frames, frame ms p50 {Percentile(elsewhere.Select(f => f.Ms), 0.5):F2}, " +
              $"p99 {Percentile(elsewhere.Select(f => f.Ms), 0.99):F2}, max {elsewhere.Select(f => f.Ms).DefaultIfEmpty().Max():F2}; " +
              $"most physics steps in one frame {elsewhere.Select(f => f.Steps).DefaultIfEmpty().Max()}, frames with more than one: {elsewhere.Count(f => f.Steps > 1)}");

        foreach (var slow in elsewhere.Where(f => f.Ms > 2 * tickMs))
            Print($"   long frame away from forks at {slow.Path:F0} m: {slow.Ms:F1} ms, GC paused {slow.GcMs:F1} ms (gen0 {slow.Gen0}, gen1 {slow.Gen1}, gen2 {slow.Gen2}); next frame {frames.ElementAtOrDefault(slow.Index + 1)?.Steps} steps");

        foreach (var fork in forks)
        {
            var taken = (ForkTakenEvent)fork.Event;
            // Everything the scene timed in the physics step the fork was taken in.
            var parts = published
                .Where(p => p.Event is RouteChangeAppliedEvent && p.PhysicsFrame == fork.PhysicsFrame)
                .Select(p => (RouteChangeAppliedEvent)p.Event)
                .ToList();
            Print($"-- Fork at {taken.Path:F0} m (split {taken.SplitIndex}, detour depth {taken.DetourDepth}, {(taken.Correct ? "correct" : "wrong")}):");
            foreach (var part in parts)
                Print($"     {part.Part,-18} {part.Milliseconds,8:F2} ms");

            var window = frames.Where(f => f.Usec >= fork.Usec && (f.Usec - fork.Usec) / 1e6 <= Window).ToList();
            var hitch = window.FirstOrDefault();
            var next = window.Skip(1).Take(4).ToList();
            Print($"     the frame it was taken in: {hitch?.Ms:F1} ms (GC {hitch?.GcMs:F1} ms); then {string.Join(", ", next.Select(f => $"{f.Ms:F1} ms/{f.Steps} steps"))}");
            Print($"     within {Window} s: longest frame {window.Select(f => f.Ms).DefaultIfEmpty().Max():F1} ms " +
                  $"({window.Select(f => f.Ms).DefaultIfEmpty().Max() / tickMs:F1} physics ticks), most steps in one frame {window.Select(f => f.Steps).DefaultIfEmpty().Max()}");
            var hitches = published.Where(p => p.Event is FrameHitchEvent && p.Usec >= fork.Usec && (p.Usec - fork.Usec) / 1e6 <= Window)
                .Select(p => (FrameHitchEvent)p.Event).ToList();
            Print($"     FrameHitchEvents within {Window} s: {hitches.Count} ({string.Join(", ", hitches.Select(h => $"{h.FrameMs:F1} ms/{h.PhysicsSteps} steps"))})");
        }

        // The camera, one physics step at a time: how its move across the road (Z) changes from one step to the next.
        var settledSteps = steps.Where(s => (s.Usec - frames[0].Usec) / 1e6 > 2).ToList();
        var accelerations = new List<(Step Step, float Accel)>();
        for (var i = 2; i < settledSteps.Count; i++)
        {
            if (settledSteps[i].PhysicsFrame - settledSteps[i - 2].PhysicsFrame != 2)
                continue;
            accelerations.Add((settledSteps[i], MathF.Abs(settledSteps[i].Z - 2 * settledSteps[i - 1].Z + settledSteps[i - 2].Z)));
        }

        var atForks = accelerations.Where(a => forks.Any(f => a.Step.Path >= ((ForkTakenEvent)f.Event).Path - 50 && a.Step.Path <= ((ForkTakenEvent)f.Event).Path + release + 150)).ToList();
        var away = accelerations.Except(atForks).ToList();
        Print($"Camera across the road, change in its move per physics step: at forks (50 m before the nose to {release + 150:F0} m after) " +
              $"max {atForks.Select(a => a.Accel).DefaultIfEmpty().Max() * 100:F2} cm, p99 {Percentile(atForks.Select(a => (double)a.Accel), 0.99) * 100:F2} cm; " +
              $"elsewhere (bends) max {away.Select(a => a.Accel).DefaultIfEmpty().Max() * 100:F2} cm, p99 {Percentile(away.Select(a => (double)a.Accel), 0.99) * 100:F2} cm");
        var fastest = atForks.Count > 0 ? atForks.Max(a => Velocity(settledSteps, a.Step)) : 0;
        var fastestAway = away.Count > 0 ? away.Max(a => Velocity(settledSteps, a.Step)) : 0;
        Print($"Camera across the road, fastest move: at forks {fastest * Engine.PhysicsTicksPerSecond:F2} m/s, elsewhere {fastestAway * Engine.PhysicsTicksPerSecond:F2} m/s");
    }

    private static float Velocity(List<Step> steps, Step step)
    {
        var i = steps.IndexOf(step);
        return i > 0 ? MathF.Abs(steps[i].Z - steps[i - 1].Z) : 0;
    }

    private static double Percentile(IEnumerable<double> values, double p)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? 0 : sorted[Math.Clamp((int)Math.Ceiling(p * sorted.Count) - 1, 0, sorted.Count - 1)];
    }

    private static void WriteCsv(string name, List<Frame> frames, List<Step> steps, List<Published> published)
    {
        var dir = ProjectSettings.GlobalizePath("user://fork-jolt-probe");
        System.IO.Directory.CreateDirectory(dir);
        var c = CultureInfo.InvariantCulture;
        System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, $"{name}-frames.csv"),
            new[] { "frame,usec,ms,steps,camera_x,camera_z,path,gc_ms,gen0,gen1,gen2" }.Concat(frames.Select(f =>
                string.Join(",", f.Index, f.Usec, f.Ms.ToString(c), f.Steps, f.CameraX.ToString(c), f.CameraZ.ToString(c), f.Path.ToString(c), f.GcMs.ToString(c), f.Gen0, f.Gen1, f.Gen2))));
        System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, $"{name}-steps.csv"),
            new[] { "physics_frame,usec,camera_z,camera_x,path" }.Concat(steps.Select(s =>
                string.Join(",", s.PhysicsFrame, s.Usec, s.Z.ToString(c), s.X.ToString(c), s.Path.ToString(c)))));
        System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, $"{name}-events.csv"),
            new[] { "usec,physics_frame,event" }.Concat(published.Select(p =>
                $"{p.Usec},{p.PhysicsFrame},\"{p.Event.ToString()!.Replace("\"", "'")}\"")));
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; ++i)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
