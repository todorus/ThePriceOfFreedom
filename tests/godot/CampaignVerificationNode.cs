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
using InteractiveFiction.Chapters.Events;
using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Roads.Authoring;
using InteractiveFiction.SaveGames.Nodes;
using InteractiveFiction.Story.Events;
using InteractiveFiction.World.Events;
using InteractiveFiction.Driving.Events;

/// <summary>Plays the default canonical campaign through the real map, chapter screens and skipped drives.</summary>
public partial class CampaignVerificationNode : Node
{
    private const string CityMap = "res://scenes/city_map.tscn";
    private const string Story = "res://content/stories/story/story.json";
    private readonly List<IDomainEvent> _events = [];
    private readonly Queue<string> _picks = new(new[]
    {
        "Meet the Heiress", "Meet the Treasurer", "Hear the Shepard out", "Deliver the Shepard's box", "Go home",
        "Meet the Heiress", "Meet the Treasurer", "Meet the Shepard", "Retrieve the Treasurer's module",
        "Return the module to the Treasurer", "Go home",
        "Meet the Heiress", "Meet the Shepard", "Retrieve the Heiress's capsule",
        "Return the capsule to the Heiress", "Go home",
        "Meet the Heiress, and John", "Retrieve the archive for the Heiress", "Drop Linda off",
        "Take the archive to the Heiress", "Go home",
    });

    // The campaign is saved at every map hub: into a file of its own, so the player's save is left alone.
    private const string SavePath = "user://campaign-verification-save.json";

    public override async void _Ready()
    {
        var save = GetTree().Root.GetNodeOrNull<SaveGameNode>("SaveGame");
        var playerSave = save?.SavePath;
        if (save is not null)
            save.SavePath = SavePath;
        try
        {
            await Verify();
            GD.Print("CAMPAIGN VERIFICATION PASSED: all four chapters, map choices, substation, registrar and nine resumed missions, without power tracking.");
            RestoreSave(save, playerSave);
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GD.PrintErr("Recent events: " + string.Join(", ", _events.TakeLast(30).Select(e => e.GetType().Name)));
            RestoreSave(save, playerSave);
            VerificationExit.Quit(this, 1);
        }
    }

    private static void RestoreSave(SaveGameNode? save, string? playerSave)
    {
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
        if (save is not null && playerSave is not null)
            save.SavePath = playerSave;
    }

    private async Task Verify()
    {
        var deferred = OS.GetCmdlineUserArgs().Contains("--deferred");
        var network = GD.Load<RoadNetworkResource>("res://content/roads/city_map.tres").ToRoadNetwork();
        var main = VerificationScene.Load("res://scenes/main.tscn").Instantiate();
        var bus = main.GetNode<EventBusNode>("EventBus");
        bus.DomainEvent += dto => _events.Add(dto.Value);
        if (deferred)
            main.GetNode<SceneSwitcherNode>("SceneSwitcher").SceneLoaded += root => Defer(root);
        AddChild(main);
        await Until(() => _events.OfType<SceneChangedEvent>().Any(e => e.ScenePath.EndsWith("start_menu.tscn")), "the start menu");
        Publish(bus, new SceneChangeRequestedEvent(CityMap));

        var picked = new HashSet<(string, int)>();
        var deadline = Time.GetTicksMsec() + 180_000;
        while (!_events.OfType<StoryEndedEvent>().Any())
        {
            Check(Time.GetTicksMsec() < deadline, "Campaign timed out; next pick: " + _picks.FirstOrDefault());
            if (_events.OfType<StoryFailedEvent>().LastOrDefault() is { } failure)
                throw new Exception("Campaign failed: " + failure);
            var offered = _events.OfType<MapOptionsOfferedEvent>().LastOrDefault();
            if (offered is { Options.Count: > 0 } && picked.Add((offered.StoryId, offered.Turn)))
            {
                Check(_picks.Count > 0, "Unexpected extra map choices.");
                var description = _picks.Dequeue();
                var option = offered.Options.SingleOrDefault(option => option.Description == description)
                    ?? throw new Exception($"Missing {description}: {string.Join(", ", offered.Options.Select(o => o.Description))}");
                var world = _events.OfType<WorldStateChangedEvent>().Last().World;
                Check(world.Contains<InteractiveFiction.Locations.Models.Location>(option.Location.Value), "Unknown map location: " + option.Location);
                if (option.Destination is { } destination)
                    Check(network.RouteBetween(option.Location, destination) is { Count: > 1 }, "Mission has no road route: " + option);
                GD.Print($"Campaign: {description}");
                Publish(bus, new MapOptionChosenEvent(offered.StoryId, offered.Turn, option.Index));
            }
            // Debug skip uses the real dialog and driving adapters; title screens finish through their animations.
            var screen = _events.OfType<StoryScreenShownEvent>().LastOrDefault();
            if (screen is null || _events.OfType<StoryScreenFinishedEvent>().Any(e => e.StoryId == screen.StoryId && e.Turn == screen.Turn))
                await PressTab();
            await Frames(8);
        }

        Check(_picks.Count == 0, "Campaign ended before all choices were made.");
        Check(_events.OfType<StoryLoadedEvent>().All(e => e.StoryId == Story), "A different story was loaded.");
        var chapters = _events.OfType<StoryScreenShownEvent>().Select(e => e.Screen).OfType<ChapterHeading>().ToArray();
        Check(chapters.Select(c => c.Number).SequenceEqual(new[] { 1, 2, 3, 4 }), "Chapter order is wrong.");
        Check(chapters.Select(c => c.Title).SequenceEqual(new[] { "The Cover-Up", "The Promise", "The Price", "The Betrayal" }), "Chapter titles are wrong.");
        Check(!_events.OfType<StoryScreenShownEvent>().Any(e => e.Screen is PowerShift), "A power shift was shown.");
        Check(!_events.OfType<StoryVariablesWriteRequestedEvent>().Any(e => e.Values.Keys.Any(name => name.Contains("_power"))), "Chapter screen tried to record power.");
        Check(_events.OfType<StorySuspendedEvent>().Count() == 9, "Each of nine missions must suspend the campaign.");
        Check(_events.OfType<DriveFinishedEvent>().Count() == 9 && _events.OfType<DriveFinishedEvent>().All(e => e.DeadlineMet), "Nine drives must finish on time.");
        Check(_events.OfType<DriveRequestedEvent>().Any(e => e.Destination?.Value == "power_substation"), "The campaign never drove to the substation.");
        Check(_events.OfType<DriveRequestedEvent>().Any(e => e.Destination?.Value == "registrar"), "The campaign never drove to the registrar.");
        var finalWorld = _events.OfType<WorldStateChangedEvent>().Last().World;
        Check(finalWorld.PlayerCharacter()?.Location?.Value == "garage", "The campaign did not finish at home.");
    }

    private async Task PressTab()
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab, Pressed = true });
        await Frames(2);
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab, Pressed = false });
        await Frames(2);
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Until(Func<bool> condition, string what)
    {
        var deadline = Time.GetTicksMsec() + 30_000;
        while (!condition())
        {
            Check(Time.GetTicksMsec() < deadline, "Timed out waiting for " + what);
            await Frames(1);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Publish(EventBusNode bus, IDomainEvent value) =>
        bus.OnDomainEvent(new DomainEventDto { Value = value });

    private static IEnumerable<Node> Descendants(Node node) =>
        node.GetChildren().SelectMany(child => Descendants(child).Prepend(child));

    private static void Defer(Node root)
    {
        foreach (var node in Descendants(root).Prepend(root))
        foreach (var signal in node.GetSignalList())
        {
            var name = signal["name"].AsStringName();
            foreach (var connection in node.GetSignalConnectionList(name))
            {
                var flags = connection["flags"].AsUInt32();
                var callable = connection["callable"].AsCallable();
                if ((flags & (uint)ConnectFlags.Persist) == 0 || (flags & (uint)ConnectFlags.Deferred) != 0 || !IsInstanceValid(callable.Target)) continue;
                node.Disconnect(name, callable);
                node.Connect(name, callable, flags | (uint)ConnectFlags.Deferred);
            }
        }
    }
}
