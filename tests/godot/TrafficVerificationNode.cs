#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;

public partial class TrafficVerificationNode : Node
{
    /// <summary>Every drive here is laid out from the same seed, so a failing check fails every run.</summary>
    private const int VerificationSeed = 1;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            CheckResources();
            foreach (var deferred in new[] { false, true })
                await CheckMotionBlur(deferred);
            foreach (var deferred in new[] { false, true })
                foreach (var direction in new[] { TravelDirection.Right, TravelDirection.Left })
                    await CheckDrive(direction, deferred);
            foreach (var deferred in new[] { false, true })
                await CheckArrival(deferred);
            GD.Print("TRAFFIC VERIFICATION PASSED: both directions, synchronous/deferred wiring, motion blur, distance and arrival, lane changes, collisions, lights, colours, bounds, reinitialization, stale frames, despawning, invalid configuration.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private void CheckResources()
    {
        var resource = new TrafficResource();
        var changes = 0;
        resource.Changed += () => changes++;
        foreach (var property in typeof(TrafficResource).GetProperties()
                     .Where(p => Attribute.IsDefined(p, typeof(ExportAttribute))))
        {
            var before = changes;
            var value = property.GetValue(resource);
            if (value is float number) property.SetValue(resource, number + 1);
            else if (value is int integer) property.SetValue(resource, integer + 1);
            else if (value is float[] array) property.SetValue(resource, array);
            Check(changes == before + 1, $"Silent export: {property.Name}");
        }
        var snapshot = resource.ToTrafficSettings(new Vector3(2, 3, 8));
        resource.LaneSpeeds[0] = 999;
        Check(snapshot.LaneSpeeds[0] != 999, "Lane speeds must be a snapshot");
        Check(snapshot.CarWidth == 2 && snapshot.CarHeight == 3 && snapshot.CarLength == 8, "Bounds conversion");
        resource.Dispose();

        var type = new CarTypeResource();
        var typeChanges = 0;
        type.Changed += () => typeChanges++;
        Check(type.Weight == 1, "A car type weighs 1 by default");
        type.Weight = 3;
        type.Scene = new PackedScene();
        Check(typeChanges == 2, "Car type exports emit Changed");
        type.Weight = 3;
        Check(typeChanges == 2, "An unchanged car type write stays silent");
    }

    /// <summary>
    /// The blur is sharp below its window, builds up linearly inside it and is at its maximum above it; its screen
    /// carries the strength to its shader and is hidden while the view is sharp. A sudden drop eases the blur out at its
    /// slew rate rather than cutting it.
    /// </summary>
    private async Task CheckMotionBlur(bool deferred)
    {
        var blur = VerificationScene.Load("res://scenes/driving/motion_blur.tscn").Instantiate<MotionBlurNode>();
        var screen = blur.GetNode<MotionBlurScreenNode>("Screen");
        var material = (ShaderMaterial)screen.Material;
        if (deferred)
            foreach (var emitter in new Node[] { blur, blur.GetNode("Mask") })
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
        var emitted = new System.Collections.Generic.List<float>();
        blur.StrengthChanged += emitted.Add;
        AddChild(blur);
        await Flush();
        Check(blur.Layer < 1, $"Blur draws below the speedometer's layer (was {blur.Layer})");
        Check(blur.StartSpeed == 150 && blur.FullSpeed == 350, "Blur window defaults to 150 to 350 km/h");
        var max = blur.MaxStrength;
        var slewRate = blur.SlewRate;
        var mask = blur.GetNode<MotionBlurMaskNode>("Mask");
        Check(material.GetShaderParameter("mask").AsGodotObject() is Texture2D, "The mask reaches the shader");
        Check(mask.TransparentBg && mask.GetNode<Camera3D>("Camera").CullMask == 1u << 2, "The mask draws only the Player layer");
        // The window itself, with the easing out of the way.
        blur.SlewRate = 1e6f;

        async Task Ride(float kilometresPerHour, float expected, string label)
        {
            blur.OnBikeSpeedChanged(kilometresPerHour / 3.6f);
            await Flush();
            var strength = material.GetShaderParameter("strength").AsSingle();
            Check(Mathf.IsEqualApprox(strength, expected), $"{label}: shader strength {strength}, expected {expected}");
            Check(screen.Visible == expected > 0, $"{label}: screen visible {screen.Visible}");
            Check((mask.RenderTargetUpdateMode == SubViewport.UpdateMode.Always) == expected > 0,
                $"{label}: mask draws only while blurring ({mask.RenderTargetUpdateMode})");
        }

        await Ride(100, 0, "Below the window");
        await Ride(150, 0, "At the window's start");
        await Ride(250, max / 2, "Halfway through the window");
        await Ride(350, max, "At the window's end");
        await Ride(360, max, "Above the window");
        await Ride(120, 0, "Back below the window");

        var count = emitted.Count;
        blur.OnBikeSpeedChanged(110 / 3.6f);
        Check(emitted.Count == count, "Unchanged strength is not emitted again");

        blur.StartSpeed = 100;
        blur.FullSpeed = 300;
        blur.MaxStrength = 0.1f;
        await Ride(200, 0.05f, "Designer's window");

        blur.OnCameraFramed(Transform3D.Identity, 40, new Vector2(0.6f, -0.8f));
        await Flush();
        Check(material.GetShaderParameter("flow").AsVector2().IsEqualApprox(new Vector2(0.6f, -0.8f)), "The camera's flow reaches the shader");

        // With its own slew rate, a sudden drop from full blur passes through the strengths in between.
        blur.StartSpeed = 150;
        blur.FullSpeed = 350;
        blur.MaxStrength = max;
        await Ride(360, max, "Full blur before the drop");
        blur.SlewRate = slewRate;
        blur.OnBikeSpeedChanged(100 / 3.6f);
        var easing = max;
        for (var frame = 0; frame < 10000 && easing >= max; ++frame)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            easing = material.GetShaderParameter("strength").AsSingle();
        }
        Check(easing > 0 && easing < max, $"A sudden drop eases the blur out (first strength below full {easing}, max {max})");
        await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
        await Flush();
        Check(!screen.Visible, "The eased blur arrives at the new speed");

        RemoveChild(blur);
        blur.QueueFree();
        await Flush();
        GD.Print($"PASS motion blur: deferred={deferred}");
    }

    /// <summary>
    /// A drive asked for counts down from its distance in the corner, and once the bike reaches the target, slows the
    /// simulation evenly to a pause over its slow-down, holds it, fades to black and asks once for the start menu. The
    /// time scale is back to 1 once the scene leaves.
    /// </summary>
    private async Task CheckArrival(bool deferred)
    {
        var scene = VerificationScene.Load("res://scenes/driving/driving.tscn").Instantiate<DrivingNode>();
        var bike = scene.GetNode<BikeNode>("Bike");
        var arrival = scene.GetNode<ArrivalNode>("Arrival");
        var fade = arrival.GetNode<ScreenFadeNode>("Fade");
        var label = scene.GetNode<Label>("RemainingDistance/Remaining");
        if (deferred)
            foreach (var emitter in new Node[] { scene, bike, arrival, scene.GetNode("RemainingDistance"), scene.GetNode("DriveClock") })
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
        var published = new System.Collections.Generic.List<IDomainEvent>();
        arrival.EmitDomainEvent += dto => published.Add(dto.Value);
        DriveDto? prepared = null;
        scene.Prepared += dto => prepared = dto;
        AddChild(scene);
        await Flush();
        scene.OnDomainEvent(new DomainEventDto { Value = new DriveRequestedEvent(1250, Forks: 0, Seed: VerificationSeed) });
        await Flush();
        bike.SetPhysicsProcess(false);
        scene.GetNode<TrafficNode>("Traffic").SetPhysicsProcess(false);
        var drive = prepared!.Value!;
        var settings = drive.Settings.Arrival;
        try
        {
            Check(label.Text == "1.3 km", $"The distance left shows in the corner (was '{label.Text}')");
            Check(label.AnchorLeft == 1 && label.AnchorTop == 1, "The distance left sits in the bottom-right corner");
            Check(drive.Spine.Length > drive.Settings.Bike.StartDistance + 1250 + settings.RunOut - 1,
                $"The highway runs on past the target (length {drive.Spine.Length})");

            bike.EmitSignal(BikeNode.SignalName.Moved, Vector3.Zero, 1000f);
            await Flush();
            Check(label.Text == "250 m" && !arrival.Arriving, $"Counting down short of the target (was '{label.Text}')");

            bike.EmitSignal(BikeNode.SignalName.Moved, Vector3.Zero, drive.Distance);
            var start = Godot.Time.GetTicksMsec();
            await Flush();
            Check(arrival.Arriving && label.Text == "0 m", $"Arrives at the target (showed '{label.Text}')");
            Check(published.OfType<DriveArrivedEvent>().Count() == 1, "Arrival is published once");

            async Task Until(float seconds)
            {
                while (Godot.Time.GetTicksMsec() - start < seconds * 1000)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await Until(settings.SlowDownTime / 2);
            var halfway = (float)Engine.TimeScale;
            Check(halfway < 0.6f && halfway > 0.25f, $"Halfway through the slow-down the simulation runs at about half speed ({halfway})");
            Check(!fade.Visible, "No fade while slowing down");
            await Until(settings.SlowDownTime + settings.HoldTime / 2);
            Check(Engine.TimeScale == 0, $"Paused after the slow-down ({Engine.TimeScale})");
            Check(!fade.Visible, "No fade while the pause holds");
            Check(!published.OfType<SceneChangeRequestedEvent>().Any(), "No scene change before the fade");
            await Until(settings.SlowDownTime + settings.HoldTime + settings.FadeTime / 2);
            Check(fade.Visible && fade.Color.A > 0 && fade.Color.A < 1, $"Fading to black ({fade.Color.A})");
            await Until(settings.SlowDownTime + settings.HoldTime + settings.FadeTime + 0.2f);
            Check(fade.Color.A == 1 && fade.Color.R == 0, "Black at the end");
            var changes = published.OfType<SceneChangeRequestedEvent>().ToArray();
            Check(changes.Length == 1 && changes[0].ScenePath == "res://scenes/start_menu.tscn",
                $"Asks once for the start menu ({changes.Length})");
            Check(Engine.TimeScale == 0, "Stays paused behind the black screen");
        }
        finally
        {
            RemoveChild(scene);
            scene.QueueFree();
        }
        await Flush();
        Check(Engine.TimeScale == 1, $"The time scale is restored once the scene leaves ({Engine.TimeScale})");
        GD.Print($"PASS arrival: deferred={deferred}");
    }

    private async Task Flush()
    {
        for (var i = 0; i < 3; ++i)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>
    /// The bike rides at full throttle into a car parked across its lane, and is then freed. It must keep the speed the
    /// contact left it with and accelerate from there, not jump back to the speed it had before.
    /// </summary>
    private async Task CheckContactSlowsBike(Drive drive, TravelDirection direction, BikeNode bike, CarNode car, Label speedLabel)
    {
        static float Shown(Label label) => float.Parse(label.Text, System.Globalization.CultureInfo.InvariantCulture);
        var settings = drive.Settings.Bike;
        var speed = -1f;
        void OnSpeed(float value) => speed = value;
        bike.SpeedChanged += OnSpeed;
        var throttle = direction == TravelDirection.Right ? "Right" : "Left";

        var start = drive.StartDistance;
        var lane = drive.Layout.LaneOffset(settings.StartLane);
        var ahead = start + direction.Sign() * 15;
        var at = drive.Spine.PointAt(ahead, lane);
        var tangent = drive.Spine.TangentAt(ahead) * direction.Sign();
        var originalTransform = car.GlobalTransform;
        car.GlobalTransform = new Transform3D(
            Basis.LookingAt(new Vector3(tangent.X, 0, tangent.Y), Vector3.Up), new Vector3(at.X, 0, at.Y));

        bike.OnPrepared(new DriveDto { Value = drive });
        Input.ActionPress(throttle);
        bike.SetPhysicsProcess(true);
        try
        {
            var before = 0f;
            var touched = false;
            for (var tick = 0; tick < 120 && !touched; ++tick)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                touched = bike.GetSlideCollisionCount() > 0 && bike.GetLastSlideCollision().GetCollider() == car;
                if (!touched) before = speed;
            }
            Check(touched, "Bike reaches the car ahead");
            Check(before > settings.StartSpeed, $"Bike accelerates before contact (was {before})");
            for (var tick = 0; tick < 10; ++tick)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var blocked = speed;
            Check(blocked < 5, $"Contact with a standing car slows the bike (was {blocked} m/s, before {before} m/s)");
            var shown = Shown(speedLabel);
            Check(shown > blocked * 3.6f + 10, $"Speedometer falls to the new speed instead of snapping (showed {shown} km/h, bike {blocked * 3.6f} km/h)");
            for (var tick = 0; tick < 90; ++tick)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(Mathf.Abs(Shown(speedLabel) - speed * 3.6f) < 2, $"Speedometer arrives at the new speed (showed {Shown(speedLabel)} km/h, bike {speed * 3.6f} km/h)");
            blocked = speed;

            // Free the bike: the car leaves, and the bike must accelerate from its blocked speed.
            car.GlobalPosition += Vector3.Up * 100;
            var ticks = 10;
            for (var tick = 0; tick < ticks; ++tick)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var dt = 1f / Engine.PhysicsTicksPerSecond;
            var expected = blocked + settings.Acceleration * dt * ticks;
            Check(speed <= expected + 0.5f, $"Freed bike accelerates from its blocked speed (was {speed} m/s, expected at most {expected} m/s)");
            Check(speed > blocked, $"Freed bike accelerates (was {speed} m/s, blocked {blocked} m/s)");
        }
        finally
        {
            Input.ActionRelease(throttle);
            bike.SetPhysicsProcess(false);
            bike.SpeedChanged -= OnSpeed;
            car.GlobalTransform = originalTransform;
        }
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        bike.OnPrepared(new DriveDto { Value = drive });
    }

    private static Vector3 BoundsOf(PackedScene scene)
    {
        var car = scene.Instantiate<CarNode>();
        var size = car.Bounds!.Size;
        car.Free();
        return size;
    }

    /// <summary>The meshes a car's <c>Paint</c> reaches; a car type without them takes no palette colour.</summary>
    private static CarPaintMeshNode[] PaintMeshesOf(CarNode car) =>
        car.GetChildren().OfType<CarPaintMeshNode>().ToArray();

    private static bool IsPainted(PackedScene scene)
    {
        var car = scene.Instantiate<CarNode>();
        var painted = PaintMeshesOf(car).Length > 0;
        car.Free();
        return painted;
    }

    private async Task CheckDrive(TravelDirection direction, bool deferred)
    {
        var scene = VerificationScene.Load("res://scenes/driving/driving.tscn").Instantiate<DrivingNode>();
        var spawner = scene.GetNode<CarSpawnerNode>("CarSpawner");
        var traffic = scene.GetNode<TrafficNode>("Traffic");
        var bike = scene.GetNode<BikeNode>("Bike");
        spawner.Settings = new TrafficResource { LaneChangeChance = 1, Density = 0.6f };
        DriveDto? prepared = null;
        TrafficConfigurationDto? configuration = null;
        TrafficFrameDto? frame = null;
        scene.Prepared += dto => prepared = dto;
        spawner.TrafficConfigured += dto => configuration = dto;
        traffic.TrafficFrame += dto => frame = dto;
        if (deferred)
        {
            foreach (var emitter in new Node[] { scene, spawner, traffic, bike, scene.GetNode("Camera") })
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
        }
        AddChild(scene);
        await Flush();
        Check(prepared is null, "The drive waits to be asked for");
        scene.OnDomainEvent(new DomainEventDto { Value = new DriveRequestedEvent(3000, Seed: VerificationSeed, Direction: direction) });
        await Flush();
        traffic.SetPhysicsProcess(false);
        bike.SetPhysicsProcess(false);
        Check(prepared?.Value is not null && configuration?.Road is not null && frame is not null, "Preparation chain");
        var drive = prepared!.Value!;
        Check(spawner.GetChildCount() > 0, "Scene cars spawned");
        var initialFrame = frame!;
        var initialConfiguration = configuration!;
        var first = spawner.GetChildren().OfType<CarNode>().First();
        var shape = first.GetNode<CollisionShape3D>("Collision");
        Check(shape.Shape == first.Bounds, "Bounds shared with collision");
        var mountChildren = first.GetNode<Node3D>("Headlight").GetChildren();
        var beams = mountChildren.OfType<SpotLight3D>().ToList();
        Check(beams.Count > 0 && beams.All(beam => beam.Owner == first), "At least one authored beam under its mount");
        Check(mountChildren.All(child => child.Owner == first), "Nothing generated at runtime under the headlight mount");
        foreach (var path in new[] { "Headlight/HeadlightLeft", "Headlight/HeadlightRight", "TailLight/TailLightLeft", "TailLight/TailLightRight" })
        {
            var lens = first.GetNode<MeshInstance3D>(path);
            Check(lens.Owner == first && lens.Mesh is not null, "Lens authored in the packed scene");
            Check(lens.GetParent() is not SpotLight3D, "Lens placement independent of beam");
            Check(((StandardMaterial3D)lens.Mesh!.SurfaceGetMaterial(0)).EmissionEnabled, "Emissive lens");
        }
        var editableLens = first.GetNode<MeshInstance3D>("TailLight/TailLightLeft");
        var lampPosition = editableLens.Position + Vector3.Up;
        editableLens.Position = lampPosition;
        var headlightLens = first.GetNode<MeshInstance3D>("Headlight/HeadlightLeft");
        var headlightLensPosition = headlightLens.GlobalPosition;
        beams[0].RotateX(0.1f);
        Check(editableLens.Position == lampPosition && headlightLens.GlobalPosition == headlightLensPosition,
            "Moving beam preserves authored lens placement");
        foreach (var beam in beams)
            Check(!beam.ShadowEnabled && beam.LightVolumetricFogEnergy == 0, "Traffic beam settings");
        var originalBounds = first.Bounds!.Size;
        var expected = configuration!.Road!.Settings;
        var envelope = spawner.CarTypes.Select(type => BoundsOf(type.Scene!)).Aggregate(Vector3.Zero, (a, b) => a.Max(b));
        Check(Mathf.IsEqualApprox(expected.CarWidth, envelope.X) &&
              Mathf.IsEqualApprox(expected.CarHeight, envelope.Y) &&
              Mathf.IsEqualApprox(expected.CarLength, envelope.Z), "Traffic dimensions are the largest car type's");
        var scenes = spawner.CarTypes.Select(type => type.Scene!.ResourcePath).ToArray();
        Check(scenes.Length >= 2, "The driving scene spawns more than one car type");
        var mix = new TrafficCarMix(spawner.CarTypes.Select(type => type.Weight).ToImmutableArray());
        foreach (var placement in initialFrame.Cars)
        {
            var car = spawner.GetNode<CarNode>($"Car{placement.Id.Lane}_{placement.Id.Slot}");
            Check(car.SceneFilePath == scenes[mix.Pick(placement.Id, expected.Seed)!.Value], "Each car is the type its id picks");
        }
        Check(initialFrame.Cars.Select(car => car.Id).Distinct().Count() == initialFrame.Cars.Count, "Unique car ids");
        // Paint is opt-in per mesh (traffic-cars.md): only the car types with a CarPaintMeshNode take the palette.
        Check(spawner.CarTypes.Any(type => IsPainted(type.Scene!)), "A car type carries paint");
        Check(frame!.Cars.Any(placement => PaintMeshesOf(
            spawner.GetNode<CarNode>($"Car{placement.Id.Lane}_{placement.Id.Slot}")).Length > 0), "Painted cars drive");
        foreach (var placement in frame!.Cars)
        {
            var car = spawner.GetNode<CarNode>($"Car{placement.Id.Lane}_{placement.Id.Slot}");
            var id = placement.Id;
            var index = (int)((ulong)(id.Slot * 7919 + id.Lane * 104729) % (ulong)spawner.CarColors.Length);
            foreach (var paint in PaintMeshesOf(car))
            {
                var material = (StandardMaterial3D)paint.GetSurfaceOverrideMaterial(0);
                Check(material.AlbedoColor == spawner.CarColors[index], "Deterministic colour formula");
                Check(Mathf.IsEqualApprox(material.EmissionEnergyMultiplier, 0.3f), "Paint glow preserved");
            }
            var along = drive.Spine.Project(new System.Numerics.Vector2(
                car.GlobalPosition.X, car.GlobalPosition.Z), drive.StartDistance).Distance;
            var tangent = drive.Spine.TangentAt(along) * direction.Sign();
            Check((-car.GlobalBasis.Z).Dot(new Vector3(tangent.X, 0, tangent.Y)) > 0, "Car faces travel");
        }

        var probe = new CharacterBody3D { CollisionLayer = 0, CollisionMask = 1 };
        probe.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.45f } });
        AddChild(probe);
        var forward = -first.GlobalBasis.Z;
        probe.GlobalPosition = first.GlobalPosition + Vector3.Up * originalBounds.Y / 2 - forward * 10;
        // Direct physics queries and movement verify the authored box in the physics world.
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var hits = GetViewport().World3D.DirectSpaceState.IntersectShape(new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = 0.1f },
            Transform = new Transform3D(Basis.Identity, first.GlobalPosition + Vector3.Up * originalBounds.Y / 2),
            CollisionMask = 1,
        });
        Check(hits.Any(hit => hit["collider"].AsGodotObject() == first), "Authored car collision active");
        var collision = probe.MoveAndCollide(forward * 20);
        Check(collision?.GetCollider() is CarNode, "Character body stopped by car collision");
        RemoveChild(probe);
        probe.QueueFree();

        var speedLabel = scene.GetNode<Label>("Speedometer/Speed/Value");
        var unitLabel = scene.GetNode<Label>("Speedometer/Speed/Unit");
        Check(float.TryParse(speedLabel.Text, System.Globalization.CultureInfo.InvariantCulture, out _),
            $"Speedometer shows the bike's speed (was '{speedLabel.Text}')");
        Check(unitLabel.Text == "km/h", $"Speedometer shows its unit beside the speed (was '{unitLabel.Text}')");
        var unitX = unitLabel.GlobalPosition.X;
        var speedBefore = speedLabel.Text;
        await CheckContactSlowsBike(drive, direction, bike, first, speedLabel);
        Check(speedLabel.Text != speedBefore && Mathf.IsEqualApprox(unitLabel.GlobalPosition.X, unitX),
            $"Speedometer's unit keeps its place while the speed changes ('{speedBefore}' to '{speedLabel.Text}', unit at {unitX} then {unitLabel.GlobalPosition.X})");

        // The bike's speed reaches the motion blur through the driving scene's own wiring.
        var blur = scene.GetNode<MotionBlurNode>("MotionBlur");
        var blurScreen = blur.GetNode<MotionBlurScreenNode>("Screen");
        var blurMaterial = (ShaderMaterial)blurScreen.Material;
        blur.SlewRate = 1e6f; // The wiring, not the easing, is under test here.
        var player = 1u << 2;
        Check((bike.GetNode<MeshInstance3D>("Lean/Mesh").Layers & player) != 0, "The bike is on the Player layer");
        Check((bike.GetNode<MeshInstance3D>("Trail/Ribbon").Layers & player) != 0, "The trail is on the Player layer");
        Check(bike.GetNode("Headlight").GetChildren().OfType<MeshInstance3D>().All(lens => (lens.Layers & player) != 0),
            "The bike's lenses are on the Player layer");
        var camera = scene.GetNode<Camera3D>("Camera");
        var maskCamera = blur.GetNode<Camera3D>("Mask/Camera");
        Check(maskCamera.GlobalTransform.IsEqualApprox(camera.GlobalTransform) && Mathf.IsEqualApprox(maskCamera.Fov, camera.Fov),
            "The mask is framed like the driving camera");
        var screenSize = blur.ScreenSize();
        var maskSize = blur.GetNode<SubViewport>("Mask").Size;
        Check(maskSize == new Vector2I(Mathf.RoundToInt(screenSize.X / 2f), Mathf.RoundToInt(screenSize.Y / 2f)),
            $"The mask is half the screen's resolution ({maskSize} for {screenSize})");
        bike.EmitSignal(BikeNode.SignalName.SpeedChanged, 100 / 3.6f);
        await Flush();
        Check(!blurScreen.Visible, "Driving scene is sharp below the blur's window");
        bike.EmitSignal(BikeNode.SignalName.SpeedChanged, 360 / 3.6f);
        await Flush();
        Check(blurScreen.Visible && Mathf.IsEqualApprox(blurMaterial.GetShaderParameter("strength").AsSingle(), blur.MaxStrength),
            "Driving scene blurs fully above the blur's window");
        bike.EmitSignal(BikeNode.SignalName.SpeedChanged, 0f);
        await Flush();
        Check(!blurScreen.Visible, "Driving scene is sharp again at a standstill");
        var flow = blurMaterial.GetShaderParameter("flow").AsVector2();
        Check(flow.X * direction.Sign() < -0.5f && Mathf.IsEqualApprox(flow.Length(), 1),
            $"The world streams past against the direction of travel (flow {flow}, travelling {direction})");

        var changedLane = false;
        var oldCars = spawner.GetChildren().OfType<CarNode>().ToArray();
        var distance = drive.StartDistance;
        var bikeOffset = LineWatch.OffsetOf(drive.Layout, 1);
        // The bike rides the road the drive starts on, short of its first split, which this checks lane changes against.
        var ridden = (drive.Network.OpenFork?.Path ?? float.MaxValue) - 60;
        var seenTypes = new HashSet<string>();
        for (var tick = 0; tick < 1800 && tick * 40f / 30 < ridden; ++tick)
        {
            foreach (var car in spawner.GetChildren().OfType<CarNode>())
                seenTypes.Add(car.SceneFilePath);
            distance += direction.Sign() * 40f / 30;
            var position = drive.Spine.PointAt(distance, bikeOffset);
            traffic.OnBikeMoved(new Vector3(position.X, 0, position.Y), distance);
            traffic._PhysicsProcess(1.0 / 30);
            if (tick % 15 == 0) await Flush();
            if (frame is { } current)
                foreach (var car in current.Cars)
                {
                    var point = drive.Spine.Project(new System.Numerics.Vector2(car.Transform.Origin.X, car.Transform.Origin.Z), distance);
                    if (Math.Abs(point.Offset - drive.Layout.LaneOffset(car.Id.Lane)) > 0.5f) changedLane = true;
                }
        }
        await Flush();
        Check(changedLane, "Lane changes presented");
        Check(seenTypes.SetEquals(scenes), $"Every car type drives in the traffic (saw {string.Join(", ", seenTypes)})");
        Check(oldCars.Any(car => !GodotObject.IsInstanceValid(car) || !car.IsInsideTree()), "Cars despawn");
        Check(spawner.GetChildCount() == frame!.Cars.Count, "Complete snapshot reconciliation");
        var newest = frame!;
        spawner.OnTrafficFrame(initialFrame);
        Check(spawner.GetChildCount() == newest.Cars.Count, "Out-of-order frame ignored");

        // Reprepare twice before deferred frames arrive; both old generations must be ignored.
        first = spawner.GetChildren().OfType<CarNode>().First();
        // Grow past every car type, so the edited bounds become the traffic's envelope.
        var editedBounds = envelope + new Vector3(0.3f, 0.3f, 1);
        first.Bounds!.Size = editedBounds;
        spawner.CarColors = [];
        spawner.OnPrepared(prepared);
        spawner.OnPrepared(prepared);
        await Flush();
        traffic.OnConfigured(initialConfiguration);
        traffic._PhysicsProcess(1.0 / 30);
        await Flush();
        Check(frame!.Generation == configuration!.Generation, "Old configuration ignored");
        Check(Mathf.IsEqualApprox(configuration!.Road!.Settings.CarLength, editedBounds.Z) &&
              Mathf.IsEqualApprox(configuration.Road.Settings.CarWidth, editedBounds.X) &&
              Mathf.IsEqualApprox(configuration.Road.Settings.CarHeight, editedBounds.Y), "Edited bounds configure traffic");
        Check(spawner.GetChildCount() == frame!.Cars.Count, "Deferred reinitialization");
        spawner.OnTrafficFrame(newest);
        Check(spawner.GetChildCount() == frame.Cars.Count, "Previous generation ignored");
        var whiteCars = spawner.GetChildren().OfType<CarNode>().Where(car => PaintMeshesOf(car).Length > 0).ToArray();
        Check(whiteCars.Length >= 2, "Two painted cars to compare");
        Check(whiteCars.SelectMany(PaintMeshesOf).All(paint => ((StandardMaterial3D)paint
            .GetSurfaceOverrideMaterial(0)).AlbedoColor == Colors.White), "Empty palette white fallback");
        var mat = (StandardMaterial3D)PaintMeshesOf(whiteCars[0])[0].GetSurfaceOverrideMaterial(0);
        mat.AlbedoColor = Colors.Black;
        Check(((StandardMaterial3D)PaintMeshesOf(whiteCars[1])[0]
            .GetSurfaceOverrideMaterial(0)).AlbedoColor == Colors.White, "Independent instance material");
        first.Bounds.Size = originalBounds;

        var validTypes = spawner.CarTypes;
        var invalidRoot = new CarNode();
        var invalidScene = new PackedScene();
        invalidScene.Pack(invalidRoot);
        invalidRoot.Free();
        var onlyFirst = new Godot.Collections.Array<CarTypeResource>
        {
            new() { Scene = validTypes[0].Scene, Weight = 1 },
            new() { Scene = validTypes[1].Scene, Weight = 0 },
        };
        spawner.CarTypes = onlyFirst;
        Check(spawner._GetConfigurationWarnings().Length == 0, "A car type weighing 0 is no warning");
        spawner.OnPrepared(prepared);
        await Flush();
        traffic._PhysicsProcess(1.0 / 30);
        await Flush();
        Check(spawner.GetChildCount() > 0 && spawner.GetChildren().OfType<CarNode>()
            .All(car => car.SceneFilePath == validTypes[0].Scene!.ResourcePath), "A car type weighing 0 never spawns");
        spawner.CarTypes = [new() { Scene = invalidScene, Weight = 5 }, new() { Scene = validTypes[1].Scene, Weight = 1 }];
        Check(spawner._GetConfigurationWarnings().Length == 1, "An invalid car type warns");
        spawner.OnPrepared(prepared);
        await Flush();
        traffic._PhysicsProcess(1.0 / 30);
        await Flush();
        Check(spawner.GetChildCount() > 0 && spawner.GetChildren().OfType<CarNode>()
            .All(car => car.SceneFilePath == validTypes[1].Scene!.ResourcePath), "An invalid car type is skipped, the rest spawn");
        spawner.CarTypes = [new() { Scene = invalidScene, Weight = 1 }];
        Check(spawner._GetConfigurationWarnings().Length > 0, "Missing bounds warning");
        spawner.OnPrepared(prepared);
        await Flush();
        Check(configuration!.Road is null && spawner.GetChildCount() == 0, "Missing bounds prevent spawning");
        spawner.OnTrafficFrame(newest);
        Check(spawner.GetChildCount() == 0, "Disabled spawner ignores queued frames");
        spawner.CarTypes = [];
        Check(spawner._GetConfigurationWarnings().Length > 0, "Missing scene warning");
        spawner.OnPrepared(prepared);
        await Flush();
        Check(configuration!.Road is null && spawner.GetChildCount() == 0, "Invalid configuration clears traffic");
        var lastFrame = frame;
        traffic._PhysicsProcess(1);
        await Flush();
        Check(ReferenceEquals(frame, lastFrame), "Invalid configuration stops simulation");
        spawner.CarTypes = validTypes;

        RemoveChild(scene);
        scene.QueueFree();
        await Flush();
        GD.Print($"PASS integrated drive: {direction}, deferred={deferred}");
    }
}
