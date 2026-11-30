#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;
using BlipsAndBlops.EventBus.Model;
using DriveDto = InteractiveFiction.Driving.Dto.DriveDto;

/// <summary>
/// Plays the driving scene into a wrong fork and saves what the nav display looks like on the way: the split coming up,
/// in the fork before its nose, down the leg of the fork taken, rerouting (twice, to see the spinner turn), and the
/// detour's own split after it. Each is saved whole and as the nav panel alone, enlarged, to the folder given as
/// <c>--out=&lt;folder&gt;</c> after <c>--</c> (default <c>/tmp/nav-display</c>). With <c>--left</c> it drives to the
/// left, where the nav display sits in the bottom-left corner and its arrows point left. While it reroutes, it also checks that only
/// the spinner is drawn in the panel, and that it is drawn in its middle. It needs a real renderer, not headless.
/// </summary>
public partial class NavDisplayCaptureNode : Node
{
    private const float Step = 4f;
    private const int PanelZoom = 3;
    private string _out = "/tmp/nav-display";
    private TravelDirection _direction = TravelDirection.Right;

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
                else if (arg == "--left")
                    _direction = TravelDirection.Left;
            DirAccess.MakeDirRecursiveAbsolute(_out);
            await Capture();
            GD.Print($"NAV DISPLAY CAPTURE PASSED: saved to {_out}");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task Capture()
    {
        var scene = VerificationScene.Load("res://scenes/driving/driving.tscn").Instantiate<DrivingNode>();
        var bike = scene.GetNode<BikeNode>("Bike");
        var nav = scene.GetNode<NavigationNode>("Navigation");
        var panel = nav.GetNode<Control>("Panel");
        var rerouting = nav.GetNode<Control>("Panel/Rerouting");
        DriveDto? changed = null;
        scene.RouteChanged += dto => changed = dto;

        AddChild(scene);
        await Frames(3);
        // Show the keyboard's input instructions, as the detector would once a key is pressed.
        scene.GetNode<InteractiveFiction.Controls.Nodes.InputInstructionsNode>("InputInstructions").OnDomainEvent(new DomainEventDto
        {
            Value = new InteractiveFiction.Controls.Events.InputSchemeChangedEvent(InteractiveFiction.Controls.Models.InputScheme.KeyboardMouse),
        });
        scene.OnDomainEvent(new DomainEventDto { Value = new DriveRequestedEvent(4000, Seed: 1, Direction: _direction) });
        await Frames(3);
        bike.SetPhysicsProcess(false);
        for (var frame = 0; frame < 600 && changed?.Value?.Network.OpenFork is null; frame++)
            await Frames(1);
        var drive = changed!.Value!;
        changed = null;
        var fork = drive.Network.OpenFork!;
        var wrong = fork.Correct.Other();
        var nose = fork.Branch(wrong).Nose;
        GD.Print($"First split at {fork.Path:F0} m, correct {fork.Correct}, the bike takes {wrong}");

        var point = drive.Start;
        await RideTo(bike, drive, () => point, p => point = p, fork.Path - 300, wrong);
        await Save(panel, "1-split-coming-up");
        await RideTo(bike, drive, () => point, p => point = p, fork.Path + nose / 2, wrong);
        await Save(panel, "2-in-the-fork-before-the-nose");
        while (changed is null)
        {
            point = Advance(drive.Network, point, Step, wrong);
            await Move(bike, drive, point);
        }

        var detour = changed.Value!;
        var end = detour.Network.Sections[fork.Branch(wrong).Section].PathEnd;
        await Frames(3);
        await Save(panel, "3-down-the-leg-of-the-wrong-fork");

        await RideTo(bike, detour, () => point, p => point = p, end + Step, wrong);
        await Frames(3);
        Check(rerouting.Visible, "The nav display reroutes out of the wrong fork's leg");
        await Seconds(0.5f);
        var first = await Save(panel, "4-rerouting");
        await Seconds(0.3f);
        var second = await Save(panel, "5-rerouting-a-moment-later");
        CheckSpinner(first, "rerouting");
        CheckSpinner(second, "rerouting, a moment later");
        Check(!first.GetData().SequenceEqual(second.GetData()), "The spinner turns: the panel changes from one moment to the next");

        for (var frame = 0; frame < 2000 && rerouting.Visible; frame++)
            await Frames(1);
        Check(!rerouting.Visible, "The reroute ends");
        await Frames(3);
        await Save(panel, "6-the-detours-own-split");

        RemoveChild(scene);
        scene.QueueFree();
        await Frames(3);
    }

    /// <summary>
    /// Whether only the spinner is drawn in the panel: everything brighter than the panel's background lies on a ring
    /// around the panel's middle.
    /// </summary>
    private static void CheckSpinner(Image panel, string what)
    {
        var width = panel.GetWidth();
        var height = panel.GetHeight();
        float sumX = 0, sumY = 0, minR = float.MaxValue, maxR = 0;
        var count = 0;
        var points = new System.Collections.Generic.List<Vector2>();
        // Leave the rounded corners and the panel's edge out.
        var inset = 12 * PanelZoom;
        for (var y = inset; y < height - inset; y++)
            for (var x = inset; x < width - inset; x++)
            {
                if (panel.GetPixel(x, y).Luminance < 0.6f)
                    continue;
                points.Add(new Vector2(x, y));
                count++;
            }

        Check(count > 50, $"The spinner is drawn while {what} ({count} bright pixels)");
        var centre = new Vector2(width / 2f, height / 2f);
        foreach (var p in points)
        {
            var r = p.DistanceTo(centre);
            minR = MathF.Min(minR, r);
            maxR = MathF.Max(maxR, r);
            sumX += p.X;
            sumY += p.Y;
        }

        GD.Print($"While {what}: {count} bright pixels in a {width}x{height} panel, {minR / PanelZoom:F1} to {maxR / PanelZoom:F1} px from its middle, their centroid at ({sumX / count / width:P0}, {sumY / count / height:P0})");
        Check(maxR / PanelZoom < 40, $"Only the spinner is drawn while {what}: every bright pixel is within 40 px of the panel's middle (furthest {maxR / PanelZoom:F1} px)");
        Check(minR / PanelZoom > 8, $"The spinner is a ring around the panel's middle while {what} (nearest {minR / PanelZoom:F1} px)");
    }

    private async Task<Image> Save(Control panel, string name)
    {
        await Frames(2);
        var image = GetViewport().GetTexture().GetImage();
        image.SavePng($"{_out}/{name}.png");
        var scale = GetViewport().GetFinalTransform().Scale;
        var rect = panel.GetGlobalRect();
        var region = new Rect2I((Vector2I)(rect.Position * scale), (Vector2I)(rect.Size * scale));
        var crop = image.GetRegion(region);
        crop.Resize(crop.GetWidth() * PanelZoom, crop.GetHeight() * PanelZoom, Image.Interpolation.Nearest);
        crop.SavePng($"{_out}/{name}-panel.png");
        GD.Print($"Saved {name} ({image.GetWidth()}x{image.GetHeight()}, panel {region})");
        return crop;
    }

    private async Task RideTo(BikeNode bike, Drive drive, Func<RoutePoint> get, Action<RoutePoint> set, float path, ForkSide side)
    {
        while (get().Path < path)
        {
            set(Advance(drive.Network, get(), Step, side));
            await Move(bike, drive, get());
        }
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
        var at = drive.Network.Sections[point.Section].Frame.PointAt(point.T, point.Offset);
        bike.GlobalPosition = new Vector3(at.X, 0, at.Y);
        bike.EmitSignal(BikeNode.SignalName.Moved, bike.GlobalPosition, point.Path);
        await Frames(1);
    }

    private async Task Seconds(float seconds)
    {
        var start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - start < seconds * 1000)
            await Frames(1);
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; ++i)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
