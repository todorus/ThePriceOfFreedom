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
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Locations.Nodes;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Nodes;

/// <summary>
/// Opens the city map through the real main scene with <c>map_options_story.ink.json</c>, which offers a conversation
/// and a mission at Kinashi Tower and a conversation at Bravo Labs, and saves what the map looks like:
/// <list type="bullet">
/// <item><c>offer.png</c>: as offered, nothing pointed at, every icon green, and every option listed at the top
/// left.</item>
/// <item><c>keys.png</c>: two steps down the list with the keys (<c>D</c>, then <c>Down</c>), so Kinashi Tower's mission
/// is selected: the tower lit, the mission's row pink, and its route from the tower to the old place drawn.</item>
/// <item><c>mouse.png</c>: the mouse over the icon at Bravo Labs: the labs lit, their row pink and the route there
/// drawn.</item>
/// <item><c>row.png</c>: the mouse moved over the first row of the list, Kinashi Tower's conversation: the tower lit and
/// its icon pink on the map. The row is then clicked, which must pick that option.</item>
/// </list>
/// Run it with a display, e.g.
/// <c>xvfb-run -a -s "-screen 0 1440x1024x24" godot --path . --resolution 1440x1024 tests/godot/map-options-capture.tscn -- --out=/tmp/map-options</c>.
/// </summary>
public partial class MapOptionsCaptureNode : Node
{
    private const string StoryFile = "res://tests/godot/map_options_story.ink.json";
    private const string CityMap = "res://scenes/city_map.tscn";

    private readonly List<IDomainEvent> _events = [];
    private string _out = "/tmp/map-options";

    public override async void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--out=", StringComparison.Ordinal))
                _out = arg["--out=".Length..];
        DirAccess.MakeDirRecursiveAbsolute(_out);

        try
        {
            await Capture();
            GD.Print($"MAP OPTIONS CAPTURED to {_out}");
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
        Publish(bus, new StoryImportRequestedEvent("capture", StoryFile));
        await Until(() => _events.OfType<StoryImportedEvent>().LastOrDefault(), "the import");
        Publish(bus, new SceneChangeRequestedEvent(CityMap));
        await Until(() => _events.OfType<MapOptionsOfferedEvent>().LastOrDefault(), "the options on the map", 30);
        await Frames(90);
        await Save("offer");

        await Push(new InputEventKey { Keycode = Key.D, PhysicalKeycode = Key.D, Pressed = true },
            new InputEventKey { Keycode = Key.D, PhysicalKeycode = Key.D, Pressed = false });
        await Push(new InputEventKey { Keycode = Key.Down, PhysicalKeycode = Key.Down, Pressed = true },
            new InputEventKey { Keycode = Key.Down, PhysicalKeycode = Key.Down, Pressed = false });
        await Frames(40);
        await Save("keys");

        var labs = Descendants(main).OfType<LocationMarkerNode>().Single(marker => marker.LocationId == "bravo_labs");
        var icon = Descendants(labs).OfType<MapOptionButtonNode>().Single();
        icon.EmitSignal(Control.SignalName.MouseEntered);
        await Frames(40);
        await Save("mouse");
        icon.EmitSignal(Control.SignalName.MouseExited);

        var row = Descendants(main).OfType<MapOptionRowNode>().First(entry => entry.IsVisibleInTree());
        var at = row.GetGlobalRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await Frames(40);
        await Save("row");

        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at, GlobalPosition = at });
        await Frames(2);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, GlobalPosition = at });
        var chosen = await Until(() => _events.OfType<MapOptionChosenEvent>().LastOrDefault(), "the row's option to be picked");
        var offered = _events.OfType<MapOptionsOfferedEvent>().Last();
        var picked = offered.Options.Single(option => option.Index == chosen.Index);
        if (picked.Location.Value != "kinashi_tower" || picked.Kind != InteractiveFiction.Locations.Models.MapOptionKind.Conversation)
            throw new Exception($"Clicking the first row picked {picked.Kind} '{picked.Description}' at {picked.Location}, not the tower's conversation.");
        GD.Print($"Clicking the first row picked '{picked.Description}'.");
    }

    private async Task Save(string name)
    {
        await Frames(2);
        GetViewport().GetTexture().GetImage().SavePng($"{_out}/{name}.png");
        GD.Print($"Saved {_out}/{name}.png");
    }

    private async Task Push(InputEvent press, InputEvent release)
    {
        Input.ParseInputEvent(press);
        await Frames(3);
        Input.ParseInputEvent(release);
        await Frames(2);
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
