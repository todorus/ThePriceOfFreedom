#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;
using Vector2 = System.Numerics.Vector2;

/// <summary>
/// Runs the driving scene through a detour: the bike rides the correct fork's lanes into the first split, changes to the
/// wrong fork at the last moment before its nose, rides the detour, and takes the fork back to the main route at the
/// detour's own split. The camera must keep between both forks until the nose and then follow the one taken. It checks the scene carries the detour hookup in
/// <c>src/driving/docs/detours.md</c>, and plays it synchronously and deferred, in both directions of travel.
/// </summary>
public partial class DetourVerificationNode : Node
{
    private const float Step = 4f;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            foreach (var deferred in new[] { false, true })
                foreach (var direction in new[] { TravelDirection.Right, TravelDirection.Left })
                    await CheckDetour(direction, deferred);
            GD.Print("DETOUR VERIFICATION PASSED: both directions, synchronous/deferred wiring, the nav display (in a fork, rerouting), a late change onto the wrong fork, the camera keeping between the forks and following the one taken, the remaining distance pushed back, the road built on, traffic carried over, back onto the main route, telemetry.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task CheckDetour(TravelDirection direction, bool deferred)
    {
        var scene = VerificationScene.Load("res://scenes/driving/driving.tscn").Instantiate<DrivingNode>();
        var bike = scene.GetNode<BikeNode>("Bike");
        var highway = scene.GetNode<HighwayNode>("Highway");
        var spawner = scene.GetNode<CarSpawnerNode>("CarSpawner");
        var traffic = scene.GetNode<TrafficNode>("Traffic");
        var label = scene.GetNode<Label>("RemainingDistance/Remaining");
        var nav = scene.GetNode<NavigationNode>("Navigation");
        var camera = scene.GetNode<DrivingCameraNode>("Camera");
        var framed = new List<float>();
        camera.Framed += (transform, _, _) => framed.Add(transform.Origin.Z);

        // The detour hookup is in driving.tscn itself.
        foreach (var target in new[] { "Highway", "Gantries", "Bike", "CarSpawner", "Camera", "Skyline", "RemainingDistance", "Arrival", "Navigation" })
            Check(scene.IsConnected(DrivingNode.SignalName.RouteChanged, new Callable(scene.GetNode(target), "OnRouteChanged")),
                $"Driving.RouteChanged is connected to {target}.OnRouteChanged");
        Check(scene.IsConnected(DrivingNode.SignalName.Prepared, new Callable(nav, nameof(NavigationNode.OnPrepared))),
            "Driving.Prepared is connected to Navigation.OnPrepared");
        Check(bike.IsConnected(BikeNode.SignalName.Moved, new Callable(scene, nameof(DrivingNode.OnBikeMoved))),
            "Bike.Moved is connected to Driving.OnBikeMoved");
        Check(bike.IsConnected(BikeNode.SignalName.Moved, new Callable(nav, nameof(NavigationNode.OnBikeMoved))),
            "Bike.Moved is connected to Navigation.OnBikeMoved");
        Check(nav.IsConnected(NavigationNode.SignalName.ReroutingChanged, new Callable(nav.GetNode("Panel/Rerouting"), CanvasItem.MethodName.SetVisible)),
            "Navigation.ReroutingChanged is connected to Panel/Rerouting.set_visible");
        Check(nav.IsConnected(NavigationNode.SignalName.GuidanceVisibilityChanged, new Callable(nav.GetNode("Panel/Layout"), CanvasItem.MethodName.SetVisible)),
            "Navigation.GuidanceVisibilityChanged is connected to Panel/Layout.set_visible");
        if (deferred)
            foreach (var emitter in new Node[] { scene, spawner, traffic, bike, nav })
                foreach (var signal in emitter.GetSignalList())
                    foreach (var connection in emitter.GetSignalConnectionList(signal["name"].AsStringName()))
                    {
                        if ((connection["flags"].AsUInt32() & (uint)GodotObject.ConnectFlags.Persist) == 0)
                            continue;
                        var callable = connection["callable"].AsCallable();
                        var name = connection["signal"].AsSignal().Name;
                        emitter.Disconnect(name, callable);
                        emitter.Connect(name, callable, (uint)GodotObject.ConnectFlags.Deferred);
                    }

        var published = new List<IDomainEvent>();
        scene.EmitDomainEvent += dto => published.Add(dto.Value);
        DriveDto? prepared = null;
        DriveDto? changed = null;
        TrafficConfigurationDto? configuration = null;
        scene.Prepared += dto => prepared = dto;
        scene.RouteChanged += dto => changed = dto;
        var ridden = 0f;
        bike.Moved += (_, distance) => ridden = distance;
        spawner.TrafficConfigured += dto => configuration = dto;

        AddChild(scene);
        await Flush();
        scene.OnDomainEvent(new DomainEventDto { Value = new InteractiveFiction.Driving.Events.DriveRequestedEvent(4000, Seed: 1, Direction: direction) });
        await Flush();
        bike.SetPhysicsProcess(false);
        var tag = $"({direction}, {(deferred ? "deferred" : "synchronous")})";
        try
        {
            // The scene opens with only the road the bike starts on, and takes in the road through the first split as
            // when a fork is taken: straight after, built over the first frames.
            var opening = prepared!.Value!;
            Check(opening.Network.Sections.Count == 1 && opening.Network.OpenFork is null, $"The drive opens with only the road the bike starts on {tag}");
            Check(changed?.Value is { } whole && whole.Updates(opening), $"The road through the first split comes straight after it {tag}");
            var drive = changed!.Value!;
            for (var frame = 0; frame < 60 && !highway.HasBuilt(drive.Revision); frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(highway.HasBuilt(drive.Revision), $"The road through the first split is built within a second {tag}");
            changed = null;
            var fork = drive.Network.OpenFork;
            Check(fork is not null, $"A drive of 4 km splits {tag}");
            Check(label.Text == "4.0 km", $"The distance left starts at the route's length (was '{label.Text}') {tag}");
            var pieces = highway.GetChildCount();

            // The nav display shows the first split from the start, wherever the bike has rolled to: every lane, the
            // correct fork's marked.
            CheckNav(nav, drive.Progress.NextForkAt!.Value - ridden, fork!.Correct, drive.Layout.LaneCount, "the first split from the start", tag);

            // Ride towards the split: the nav display counts down to it. Ride into the correct fork's lanes, and change
            // to the wrong fork only just before its nose.
            var wrong = fork.Correct.Other();
            var nose = fork.Branch(wrong).Nose;
            var back = drive.Settings.Camera.Sanitized().Back;
            var point = drive.Start;
            var counted = false;
            var leaned = 0f;
            // A second camera, shown the same ride straight down the middle of the fork taken.
            var reference = new DrivingCameraNode();
            var referenceFramed = new List<float>();
            reference.Framed += (transform, _, _) => referenceFramed.Add(transform.Origin.Z);
            AddChild(reference);
            reference.OnPrepared(new DriveDto { Value = drive });
            reference.OnBikeMoved(Place(drive.Network, point), point.Path);
            var track = new List<float>();
            while (point.Path < fork.Path + nose + 10)
            {
                point = Advance(drive.Network, point, Step, wrong);
                var count = framed.Count;
                await Move(bike, drive, point, LateChange(drive.Network, fork, point));
                if (framed.Count > count && fork.Path - point.Path < 200)
                    track.Add(framed[^1]);
                reference.OnBikeMoved(Place(drive.Network, point), point.Path);
                if (framed.Count > count && point.Section == fork.Branch(wrong).Section && point.T < nose)
                {
                    // Until the nose the camera frames the road as it does for a bike down the middle of the fork it
                    // ends up taking, whichever lanes the bike rides: it leans towards neither fork.
                    var near = drive.Network.Sections[fork.Near.Section].Frame.PointAt(point.T, 0).Y;
                    var far = drive.Network.Sections[fork.Far.Section].Frame.PointAt(point.T, 0).Y;
                    leaned = MathF.Max(leaned, MathF.Abs(framed[^1] - referenceFramed[^1]) / MathF.Abs(near - far));
                }
                if (!counted && fork.Path - point.Path < 400)
                {
                    // Deferred, the nav display may still show the step before.
                    await Flush();
                    CheckNav(nav, drive.Progress.NextForkAt!.Value - point.Path, fork.Correct, drive.Layout.LaneCount, "the split coming up", tag);
                    counted = true;
                }
                if (changed is not null)
                    break;
            }

            await Flush();
            Check(counted, $"The nav display counted down to the split {tag}");
            var detour = published.OfType<ForkTakenEvent>().SingleOrDefault();
            Check(detour is { Correct: false, AddedDistance: 1000, DetourDepth: 0, SplitIndex: 0 }, $"The wrong fork is a detour of 1 km (was {detour}) {tag}");
            Check(detour!.Taken == wrong, $"The fork taken is the one changed to at the last moment (was {detour.Taken}) {tag}");
            GD.Print($"Before the nose the camera strayed at most {leaned:P1} of the forks' spread from where it frames a bike down the middle {tag}");
            Check(leaned < 0.01f, $"Until the nose the camera keeps between both forks, whichever lanes the bike rides (strayed {leaned:P1} of their spread) {tag}");
            RemoveChild(reference);
            reference.QueueFree();
            Check(changed?.Value is { } after && after.Revision > drive.Revision && after.Generation == drive.Generation, $"The changed drive is handed on {tag}");
            var onDetour = changed!.Value!;
            var expected = DistanceReadout.Text(onDetour.Remaining(point.Path), DistanceUnit.Kilometres);
            Check(onDetour.Remaining(point.Path) > drive.Remaining(point.Path) + 999, $"The detour pushes the target back by 1 km {tag}");
            Check(label.Text == expected, $"The distance left jumps back (was '{label.Text}', expected '{expected}') {tag}");
            Check(highway.GetChildCount() > pieces, $"The road is built on past the fork {tag}");
            Check(configuration is { Revision: var revision } && revision == onDetour.Revision, $"Traffic drives on along the road built on {tag}");
            Check(detour.ToJson().Contains("\"Correct\":false"), $"The fork taken is recorded for telemetry: {detour.ToJson()} {tag}");

            // Ride the detour to its own split, and take the fork back to the main route.
            var backFork = onDetour.Network.OpenFork!;
            Check(backFork.DetourDepth == 1 && backFork.Correct == fork.Correct, $"The detour splits again, its way back the same side {tag}");
            // Still down the leg of the wrong fork: the split it took, without a distance.
            Check(point.Path < onDetour.Network.Sections[fork.Branch(wrong).Section].PathEnd, $"The fork is taken before its leg ends {tag}");
            CheckNav(nav, null, fork.Correct, drive.Layout.LaneCount, "the split, while in its fork,", tag);
            Check(backFork.Branch(backFork.Correct).Join == JoinKind.Merge, $"The way back merges with the main route {tag}");
            changed = null;
            var followed = false;
            var settled = fork.Path + nose + onDetour.Settings.Camera.Sanitized().ForkRelease + 100;
            // The road built on starts where the branch taken ends; it is added a few stretches a frame, and must all be
            // there before the bike can see where it starts.
            var newRoad = onDetour.Network.Sections[fork.Branch(wrong).Section].PathEnd;
            var builtAt = highway.HasBuilt(onDetour.Revision) ? point.Path : float.NaN;
            var pendingSeen = highway.PendingStretches;
            var rerouted = false;
            while (point.Path < backFork.Path + backFork.Branch(backFork.Correct).Nose + 10)
            {
                point = Advance(onDetour.Network, point, Step, backFork.Correct);
                var count = framed.Count;
                await Move(bike, onDetour, point);
                if (!rerouted && point.Path >= newRoad)
                {
                    // Out of the leg of the wrong fork, the nav display reroutes: only its progress indicator shows.
                    // With the bike held still, it is the time limit that ends it.
                    rerouted = true;
                    await Flush();
                    CheckRerouting(nav, true, "out of the wrong fork's leg", tag);
                    var started = Time.GetTicksMsec();
                    while (nav.GetNode<Control>("Panel/Rerouting").Visible && Time.GetTicksMsec() - started < 10_000)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    var took = (Time.GetTicksMsec() - started) / 1000f;
                    GD.Print($"With the bike held still, the nav display rerouted for {took:F2} s {tag}");
                    Check(took > nav.RerouteSeconds - 0.25f && took < nav.RerouteSeconds + 0.5f,
                        $"The nav display reroutes for its {nav.RerouteSeconds} s, then stops (took {took:F2} s) {tag}");
                    await Flush();
                    CheckNav(nav, onDetour.Progress.NextForkAt!.Value - point.Path, backFork.Correct, drive.Layout.LaneCount, "the detour's own split", tag);
                }
                pendingSeen = Math.Max(pendingSeen, highway.PendingStretches);
                if (float.IsNaN(builtAt) && highway.HasBuilt(onDetour.Revision))
                    builtAt = point.Path;
                if (framed.Count > count && point.Path < settled)
                    track.Add(framed[^1]);
                if (!followed && point.Path >= settled && point.Section == fork.Branch(wrong).Section)
                {
                    // Well past the nose the camera follows the fork taken.
                    followed = true;
                    var taken = onDetour.Network.Sections[fork.Branch(wrong).Section].Frame.PointAt(point.T, 0).Y;
                    var other = drive.Network.Sections[fork.Branch(fork.Correct).Section].Frame.PointAt(point.T, 0).Y;
                    // The bike rides here at Step a frame, far faster than it can, and the camera eases onto the
                    // road at its own pace (Smoothing), so on a branch that bends on away it is still on its way. Held
                    // still, it settles where it aims: which fork that is, is what is checked.
                    for (var frame = 0; frame < 60; frame++)
                        await Move(bike, onDetour, point);
                    await Flush();
                    var focus = framed[^1] - back;
                    Check(MathF.Abs(focus - taken) < MathF.Abs(focus - other) / 4,
                        $"Past the nose the camera follows the fork taken (focus {focus:F1}, taken {taken:F1}, other {other:F1}) {tag}");
                }
                if (changed is not null)
                    break;
            }

            Check(followed, $"The bike rode on far enough past the nose to see where the camera went {tag}");
            CheckBuiltInTime(onDetour, builtAt, newRoad, tag);
            Check(pendingSeen > highway.StretchesPerFrame, $"The road built on past the fork is added over several frames (at most {pendingSeen} stretches waited) {tag}");
            // A step in where the camera wants to go shows as a sudden change in how fast it moves across the road.
            var jolt = Enumerable.Range(2, track.Count - 2)
                .Max(i => MathF.Abs(track[i] - 2 * track[i - 1] + track[i - 2]));
            GD.Print($"From 200 m before the split on, the camera's move across the road changed by at most {jolt:F3} m from one {Step} m step to the next {tag}");
            Check(jolt < 0.15f, $"The camera moves across the road smoothly, without a jolt (its move changed by {jolt:F3} m in one step) {tag}");

            await Flush();
            // And past the way back, too.
            var mainRoad = changed!.Value!.Network.Sections[backFork.Branch(backFork.Correct).Section].PathEnd;
            var builtBack = float.NaN;
            while (float.IsNaN(builtBack) && point.Path < mainRoad)
            {
                if (highway.HasBuilt(changed.Value!.Revision))
                    builtBack = point.Path;
                point = Advance(changed.Value!.Network, point, Step, backFork.Correct);
                await Move(bike, changed.Value!, point);
            }
            CheckBuiltInTime(changed.Value!, builtBack, mainRoad, tag);
            Check(rerouted, $"The bike rode out of the wrong fork's leg {tag}");
            // Out of the leg of the correct fork, the nav display goes straight on to what is next, without rerouting.
            while (point.Path < mainRoad + Step)
            {
                point = Advance(changed.Value!.Network, point, Step, backFork.Correct);
                await Move(bike, changed.Value!, point);
                CheckRerouting(nav, false, "out of the correct fork's leg", tag);
            }
            var returned = published.OfType<ForkTakenEvent>().Last();
            Check(returned is { Correct: true, AddedDistance: 0, DetourDepth: 1, SplitIndex: 0 }, $"Back onto the main route (was {returned}) {tag}");
            var main = changed!.Value!;
            Check(main.Network.OpenFork is { DetourDepth: 0, SplitIndex: 1 } || main.Network.OpenFork is null, $"The main route goes on to its next split {tag}");
            await Flush();
            if (main.Progress is { Upcoming: { } next, NextForkAt: { } nextAt })
                CheckNav(nav, nextAt - point.Path, next.Correct, drive.Layout.LaneCount, "the main route's next split", tag);
            else
                CheckNav(nav, main.Remaining(point.Path), null, 1, "the finish, with no split left", tag);
            // A junction is no distance, so the way back adds nothing: the distance left where it is full width again is
            // what it was where the detour split.
            var leftAtSplit = onDetour.Remaining(backFork.Path);
            var leftBack = main.Remaining(main.Progress.JunctionEnd);
            Check(MathF.Abs(leftBack - leftAtSplit) < 0.01f,
                $"The way back adds nothing (left at the split {leftAtSplit:F1}, back on the main route {leftBack:F1}) {tag}");
            Check(!published.OfType<DriveArrivedEvent>().Any(), $"The drive has not arrived {tag}");
        }
        finally
        {
            RemoveChild(scene);
            scene.QueueFree();
            await Flush();
        }
    }

    /// <summary>
    /// Whether the road built on past a fork, starting at <paramref name="newRoad"/>, was all there (at
    /// <paramref name="builtAt"/>) while the bike was still further from it than the camera sees ahead on the widest
    /// screen, with a margin.
    /// </summary>
    private static void CheckBuiltInTime(Drive drive, float builtAt, float newRoad, string tag)
    {
        var camera = drive.Settings.Camera.Sanitized();
        var sight = (1 - camera.EdgeMargin) * CameraFraming.VisibleWidth(camera.Distance, camera.FieldOfView, 2.4f);
        GD.Print($"The road built on past the fork was all there {newRoad - builtAt:F0} m before the bike reached it, which the camera sees from {sight:F0} m {tag}");
        Check(!float.IsNaN(builtAt), $"The road built on past the fork is built {tag}");
        Check(newRoad - builtAt > sight + 50, $"The road built on past the fork is all there before it can be seen (with {newRoad - builtAt:F0} m to go; sight {sight:F0} m) {tag}");
    }

    /// <summary>The place <paramref name="step"/> further along the road, taking <paramref name="side"/> at the open split.</summary>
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

        // Down the middle of the road: on a branch, clearly on it.
        return network.At(section.Id, t, 0);
    }

    /// <summary>
    /// Where the bike is at <paramref name="point"/> on its way down the wrong fork, if it rides into the correct fork's
    /// lanes and changes only just before the nose: from 150 m before the split into the correct fork's outer lane, and
    /// from 25 m before the nose over to the middle of the wrong fork, there by 5 m before it.
    /// </summary>
    private static Vector2 LateChange(RouteNetwork network, Fork fork, RoutePoint point)
    {
        var layout = network.Layout;
        var correct = fork.Correct;
        var section = network.Sections[point.Section];
        if (point.Section == fork.Parent)
        {
            var lane = section.LaneOffset(layout, correct == ForkSide.Near ? 0 : section.Lanes - 1);
            var share = Math.Clamp((point.T - (section.Length - 150)) / 100, 0, 1);
            return section.Frame.PointAt(point.T, share * lane);
        }

        if (point.Section != fork.Branch(correct.Other()).Section)
            return section.Frame.PointAt(point.T, point.Offset);
        var stay = network.Sections[fork.Branch(correct).Section];
        var inLane = stay.Frame.PointAt(point.T, stay.LaneOffset(layout, correct == ForkSide.Near ? 0 : stay.Lanes - 1));
        var change = Math.Clamp((point.T - (fork.Branch(correct.Other()).Nose - 25)) / 20, 0, 1);
        return Vector2.Lerp(inLane, section.Frame.PointAt(point.T, point.Offset), change);
    }

    /// <summary>Where <paramref name="point"/> is, in the world.</summary>
    private static Vector3 Place(RouteNetwork network, RoutePoint point)
    {
        var at = network.Sections[point.Section].Frame.PointAt(point.T, point.Offset);
        return new Vector3(at.X, 0, at.Y);
    }

    private async Task Move(BikeNode bike, Drive drive, RoutePoint point, Vector2? place = null)
    {
        var section = drive.Network.Sections[point.Section];
        var at = place ?? section.Frame.PointAt(point.T, point.Offset);
        bike.GlobalPosition = new Vector3(at.X, 0, at.Y);
        bike.EmitSignal(BikeNode.SignalName.Moved, bike.GlobalPosition, point.Path);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>
    /// Whether the nav display, as drawn, shows <paramref name="distance"/> and <paramref name="lanes"/> lane icons, top to
    /// bottom with the far fork's first, those of <paramref name="correct"/> marked; or, with no fork, the finish.
    /// </summary>
    private static void CheckNav(NavigationNode nav, float? distance, ForkSide? correct, int lanes, string what, string tag)
    {
        CheckRerouting(nav, false, what, tag);
        var text = nav.GetNode<Label>("Panel/Layout/Distance").Text;
        var icons = nav.GetNode<NavIconsNode>("Panel/Layout/Icons");
        var shown = icons.GetChildren().Select(entry => Drawn(icons, entry)).ToList();
        var expectedText = distance is { } far ? DistanceReadout.Text(far, nav.Unit) : "";
        var expected = correct is { } side
            ? Enumerable.Range(0, lanes).Select(lane => (lane < lanes / 2 ? ForkSide.Far : ForkSide.Near) == side ? "correct lane" : "wrong lane").ToList()
            : ["finish"];
        Check(text == expectedText, $"The nav display shows how far {what} is (was '{text}', expected '{expectedText}') {tag}");
        Check(shown.SequenceEqual(expected), $"The nav display shows {what} ({string.Join(", ", shown)}) {tag}");
    }

    /// <summary>What an entry of the nav display's icon list draws: a correct or wrong lane, with its texture, or the finish.</summary>
    private static string Drawn(NavIconsNode icons, Node entry) => entry switch
    {
        NavLaneNode lane when lane.Texture is not null && lane.Texture == (lane.Correct ? lane.CorrectTexture : lane.WrongTexture) =>
            lane.Correct ? "correct lane" : "wrong lane",
        NavLaneNode lane => $"lane without its texture ({lane.Texture?.ResourcePath})",
        _ when icons.Finish is not null && entry.SceneFilePath == icons.Finish.ResourcePath => "finish",
        _ => $"unknown entry {entry.Name}",
    };

    /// <summary>
    /// Whether the nav display, as drawn, is rerouting: its progress indicator shown and nothing else, or the other way
    /// round.
    /// </summary>
    private static void CheckRerouting(NavigationNode nav, bool rerouting, string what, string tag)
    {
        var indicator = nav.GetNode<Control>("Panel/Rerouting").Visible;
        var guidance = nav.GetNode<Control>("Panel/Layout").Visible;
        Check(indicator == rerouting && guidance == !rerouting,
            $"The nav display {(rerouting ? "reroutes" : "does not reroute")} {what} (indicator {indicator}, icons and distance {guidance}) {tag}");
    }

    private async Task Flush()
    {
        for (var i = 0; i < 3; ++i)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
