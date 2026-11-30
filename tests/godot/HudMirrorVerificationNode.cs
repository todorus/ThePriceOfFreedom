#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Controls.Events;
using InteractiveFiction.Controls.Models;
using InteractiveFiction.Controls.Nodes;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;

/// <summary>
/// Plays the driving scene to the left and to the right, and checks that its HUD follows: going left, the speedometer
/// sits in the bottom-right corner and the nav panel in the bottom-left, each as far from its edge as it is authored
/// from the other; the nav's lanes are flipped; and the input instructions show the keys and stick for accelerating and
/// braking the other way round. Going right again, everything is as authored. It runs once with the scene's own
/// connections, and once with all of them deferred (<c>--deferred</c> after <c>--</c> runs only that). Headless.
/// </summary>
public partial class HudMirrorVerificationNode : Node
{
    private const string Keys = "res://content/input/";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            var deferredOnly = OS.GetCmdlineUserArgs().Contains("--deferred");
            if (!deferredOnly)
                await Verify(deferred: false);
            await Verify(deferred: true);
            GD.Print("HUD MIRROR VERIFICATION PASSED");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task Verify(bool deferred)
    {
        var scene = VerificationScene.Load("res://scenes/driving/driving.tscn").Instantiate<DrivingNode>();
        var bike = scene.GetNode<BikeNode>("Bike");
        var speed = scene.GetNode<Control>("Speedometer/Speed");
        var panel = scene.GetNode<Control>("Navigation/Panel");
        var icons = scene.GetNode<Container>("Navigation/Panel/Layout/Icons");
        var instructions = scene.GetNode<InputInstructionsNode>("InputInstructions");
        var keyboard = instructions.GetNode<Control>("KeyboardMouse");
        var controller = instructions.GetNode<Control>("Controller");
        if (deferred)
            Defer(scene);

        AddChild(scene);
        await Frames(2);
        bike.SetPhysicsProcess(false);
        var speedAuthored = Placement.Of(speed);
        var panelAuthored = Placement.Of(panel);
        var label = deferred ? "deferred" : "synchronous";
        Check(speedAuthored.AnchorRight == 0 && panelAuthored.AnchorLeft == 1,
            $"{label}: the speedometer is authored bottom-left and the nav bottom-right ({speedAuthored}, {panelAuthored})");

        // Show the keyboard's instruction, as the detector would; the hidden controller's mirrors all the same.
        instructions.OnDomainEvent(new DomainEventDto { Value = new InputSchemeChangedEvent(InputScheme.KeyboardMouse) });

        foreach (var direction in new[] { TravelDirection.Left, TravelDirection.Right, TravelDirection.Left })
        {
            scene.OnDomainEvent(new DomainEventDto { Value = new DriveRequestedEvent(4000, Seed: 1, Direction: direction) });
            await Frames(3);
            var mirrored = direction == TravelDirection.Left;
            var at = $"{label}, to the {direction}";

            Check(Placement.Of(speed) == (mirrored ? speedAuthored.Mirrored() : speedAuthored),
                $"{at}: the speedometer is placed {Placement.Of(speed)}");
            Check(Placement.Of(panel) == (mirrored ? panelAuthored.Mirrored() : panelAuthored),
                $"{at}: the nav panel is placed {Placement.Of(panel)}");
            var viewport = speed.GetViewportRect().Size.X;
            Check(mirrored == speed.GetGlobalRect().GetCenter().X > viewport / 2,
                $"{at}: the speedometer's centre is at {speed.GetGlobalRect().GetCenter().X} of {viewport}");
            // The readout, not only its box, keeps the same margin from its edge.
            var value = speed.GetNode<Control>("Value").GetGlobalRect();
            var unit = speed.GetNode<Control>("Unit").GetGlobalRect();
            var margin = mirrored ? viewport - unit.End.X : value.Position.X;
            Check(Mathf.Abs(margin - speedAuthored.OffsetLeft) < 1,
                $"{at}: the speed readout is {margin} from its edge, not {speedAuthored.OffsetLeft}");
            Check(mirrored == panel.GetGlobalRect().GetCenter().X < viewport / 2,
                $"{at}: the nav panel's centre is at {panel.GetGlobalRect().GetCenter().X} of {viewport}");

            var lanes = icons.GetChildren().OfType<NavLaneNode>().ToList();
            Check(lanes.Count > 0, $"{at}: the nav shows the first split's lanes");
            Check(lanes.All(lane => lane.Mirrored == mirrored && lane.FlipH == mirrored),
                $"{at}: every lane is {(mirrored ? "" : "not ")}flipped");

            // Keyboard: accelerating is the arrow towards the direction of travel, braking the one away from it.
            CheckKeys(keyboard, "Accelerate", towards: direction, at);
            CheckKeys(keyboard, "Brake", towards: direction == TravelDirection.Left ? TravelDirection.Right : TravelDirection.Left, at);
            // Controller: the stick pushed towards the direction of travel accelerates.
            CheckStick(controller, "Accelerate", direction, at);
            CheckStick(controller, "Brake", direction == TravelDirection.Left ? TravelDirection.Right : TravelDirection.Left, at);
            GD.Print($"{at}: HUD placed and mirrored as it should be.");
        }

        instructions.OnDomainEvent(new DomainEventDto { Value = new InputSchemeChangedEvent(InputScheme.Controller) });
        await Frames(2);
        Check(controller.Visible && !keyboard.Visible, $"{label}: the controller instruction shows once a controller is used");

        scene.QueueFree();
        await Frames(2);
    }

    /// <summary>Of the two arrows beside each other, the filled one points <paramref name="towards"/>.</summary>
    private static void CheckKeys(Control keyboard, string row, TravelDirection towards, string at)
    {
        var left = keyboard.GetNode<TextureRect>($"{row}/KeyIcons/Bottom/Left");
        var right = keyboard.GetNode<TextureRect>($"{row}/KeyIcons/Bottom/Right");
        var expectLeft = towards == TravelDirection.Left ? "keyboard_arrow_left.svg" : "keyboard_arrow_left_outline.svg";
        var expectRight = towards == TravelDirection.Right ? "keyboard_arrow_right.svg" : "keyboard_arrow_right_outline.svg";
        Check(left.Texture?.ResourcePath == Keys + expectLeft && !left.FlipH,
            $"{at}: {row}'s left key shows {left.Texture?.ResourcePath}, not {expectLeft}");
        Check(right.Texture?.ResourcePath == Keys + expectRight && !right.FlipH,
            $"{at}: {row}'s right key shows {right.Texture?.ResourcePath}, not {expectRight}");
    }

    private static void CheckStick(Control controller, string row, TravelDirection towards, string at)
    {
        var icon = controller.GetNode<TextureRect>($"{row}/Icon");
        var expect = towards == TravelDirection.Left ? "steamdeck_stick_l_left.svg" : "steamdeck_stick_l_right.svg";
        Check(icon.Texture?.ResourcePath == Keys + expect && !icon.FlipH,
            $"{at}: {row}'s stick shows {icon.Texture?.ResourcePath}, not {expect}");
    }

    /// <summary>Makes every connection the scene was saved with deferred.</summary>
    private static void Defer(Node root)
    {
        foreach (var node in All(root))
            foreach (var signal in node.GetSignalList())
                foreach (var connection in node.GetSignalConnectionList(signal["name"].AsStringName()))
                {
                    if ((connection["flags"].AsUInt32() & (uint)GodotObject.ConnectFlags.Persist) == 0)
                        continue;
                    var callable = connection["callable"].AsCallable();
                    var name = connection["signal"].AsSignal().Name;
                    node.Disconnect(name, callable);
                    node.Connect(name, callable, (uint)(GodotObject.ConnectFlags.Deferred | GodotObject.ConnectFlags.Persist));
                }
    }

    private static IEnumerable<Node> All(Node node)
    {
        yield return node;
        foreach (var child in node.GetChildren())
            foreach (var descendant in All(child))
                yield return descendant;
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private readonly record struct Placement(
        float AnchorLeft, float AnchorRight, float OffsetLeft, float OffsetRight, Control.GrowDirection Grow,
        float AnchorTop, float AnchorBottom, float OffsetTop, float OffsetBottom)
    {
        public static Placement Of(Control control) => new(
            control.AnchorLeft, control.AnchorRight, control.OffsetLeft, control.OffsetRight, control.GrowHorizontal,
            control.AnchorTop, control.AnchorBottom, control.OffsetTop, control.OffsetBottom);

        public Placement Mirrored() => this with
        {
            AnchorLeft = 1 - AnchorRight,
            AnchorRight = 1 - AnchorLeft,
            OffsetLeft = -OffsetRight,
            OffsetRight = -OffsetLeft,
            Grow = Grow switch
            {
                Control.GrowDirection.Begin => Control.GrowDirection.End,
                Control.GrowDirection.End => Control.GrowDirection.Begin,
                _ => Grow,
            },
        };
    }
}
