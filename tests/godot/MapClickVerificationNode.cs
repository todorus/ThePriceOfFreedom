#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.EventBus.Nodes;
using BlipsAndBlops.Scenes.Events;
using BlipsAndBlops.Scenes.Nodes;
using Godot;
using InteractiveFiction.Conversations.Events;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Locations.Nodes;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Nodes;

/// <summary>
/// Clicks a map option with a real mouse on the real city map, and checks the pick goes through. It opens the city map
/// through the main scene with <c>map_options_story.ink.json</c>, puts the cursor on the only icon at Bravo Labs, so
/// Godot hovers it, and clicks. Picking it leaves Bravo Labs without options, so the hovered icon is removed, and Godot
/// raises <c>mouse_exited</c> on it in the middle of the removal: that must not re-enter the map's update, which once
/// spun forever (the cover-up hung on "Hear the Shepard out").
/// <para>
/// Godot tracks no mouse hover without a display, so run it under one:
/// <c>xvfb-run -a -s "-screen 0 1440x1024x24" godot --path . --resolution 1440x1024 tests/godot/map-click-verification.tscn</c>.
/// A hang shows as the run never finishing; run it with <c>timeout</c>.
/// </para>
/// </summary>
public partial class MapClickVerificationNode : Node
{
    private const string StoryFile = "res://tests/godot/map_options_story.ink.json";
    private const string CityMap = "res://scenes/city_map.tscn";

    private readonly List<IDomainEvent> _events = [];

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            Check(DisplayServer.GetName() != "headless", "This verification needs a display: Godot tracks no mouse hover headless.");
            await Verify();
            GD.Print("MAP CLICK VERIFICATION PASSED: a real click on a hovered icon picked its option, removed the icon and the story went on.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GD.PrintErr("Events: " + string.Join(", ", _events.Select(e => e.GetType().Name)));
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task Verify()
    {
        var main = VerificationScene.Load("res://scenes/main.tscn").Instantiate();
        var bus = main.GetNode<EventBusNode>("EventBus");
        var switcher = main.GetNode<SceneSwitcherNode>("SceneSwitcher");
        bus.DomainEvent += dto => _events.Add(dto.Value);
        switcher.SceneLoaded += root =>
        {
            foreach (var story in Descendants(root).OfType<StoryNode>())
                story.PlaysImportedStory = true;
        };
        AddChild(main);

        await Until(() => _events.OfType<SceneChangedEvent>().LastOrDefault(e => e.ScenePath.EndsWith("start_menu.tscn")), "the start menu");
        Publish(bus, new StoryImportRequestedEvent("click", StoryFile));
        await Until(() => _events.OfType<StoryImportedEvent>().LastOrDefault(), "the import");
        Publish(bus, new SceneChangeRequestedEvent(CityMap));
        var offered = await Until(() => _events.OfType<MapOptionsOfferedEvent>().LastOrDefault(), "the options on the map", 30);
        await Frames(60);

        var labs = Descendants(main).OfType<LocationMarkerNode>().Single(marker => marker.LocationId == "bravo_labs");
        var icon = Descendants(labs).OfType<MapOptionButtonNode>().Single();
        // The window can be larger than the viewport the map is laid out in: the cursor and input events are in the
        // window's pixels.
        var at = GetViewport().GetFinalTransform() * icon.GetGlobalRect().GetCenter();
        Input.WarpMouse(at);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = new Vector2(1, 1) });
        await Until(() => icon.IsHovered() ? icon : null, "the icon hovered under the cursor");

        var before = _events.Count;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at, GlobalPosition = at });
        await Frames(2);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, GlobalPosition = at });

        var chosen = await Until(() => _events.Skip(before).OfType<MapOptionChosenEvent>().FirstOrDefault(), "the pick");
        Check(chosen.Index == 2 && chosen.Turn == offered.Turn, $"The click picked {chosen}, not the labs' option 2.");
        var conversation = await Until(() => _events.Skip(before).OfType<ConversationChosenEvent>().FirstOrDefault(), "the conversation");
        Check(conversation.Conversation.Location.Value == "bravo_labs", $"The conversation picked is at {conversation.Conversation.Location}.");
        await Until(() => _events.Skip(before).OfType<StoryEndedEvent>().FirstOrDefault(), "the story going on to its end", 30);
        Check(!Descendants(labs).OfType<MapOptionButtonNode>().Any(), "The picked icon was not removed.");
        Check(Descendants(main).OfType<MapOptionButtonNode>().All(button => button.IsInsideTree()), "An icon was left outside the tree.");
    }

    private static void Publish(EventBusNode bus, IDomainEvent value) =>
        bus.OnDomainEvent(new DomainEventDto { Value = value });

    private async Task<T> Until<T>(Func<T?> find, string what, double seconds = 10) where T : class
    {
        var deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (true)
        {
            if (find() is { } found)
                return found;
            if (Time.GetTicksMsec() > deadline)
                throw new Exception($"Timed out waiting for {what}.");
            await Frames(1);
        }
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static IEnumerable<Node> Descendants(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }
}
