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
using InteractiveFiction.Dialog.Events;
using InteractiveFiction.Dialog.Nodes;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Nodes;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Nodes;

/// <summary>
/// Plays the debug skip through the real main scene and city map: it imports <c>skip_story.ink.json</c>, presses Tab
/// on its first line, and checks that the dialog runs on to the mission on the map at once, having picked the first of
/// the choices on the way, with every line still read by the story. Then it picks the mission, presses Tab in the
/// drive, and checks that the drive ends at once as an arrival does, on time, and the story goes on back on the map.
/// See <c>src/dialog/docs/dialog-view.md</c> and <c>src/driving/docs/driving.md</c>.
/// </summary>
public partial class SkipVerificationNode : Node
{
    private const string StoryFile = "res://tests/godot/skip_story.ink.json";
    private const string CityMap = "res://scenes/city_map.tscn";
    private const string Driving = "res://scenes/driving/driving.tscn";

    private readonly List<IDomainEvent> _events = [];

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            var main = await OpenCityMap();
            var offered = await CheckDialogSkip(main);
            await CheckDriveSkip(main, offered);
            GD.Print("SKIP VERIFICATION PASSED: Tab in the dialog ran on to the map options at once, picking the first choice on the way, every line read by the story; Tab in the drive arrived at once, on time, and the story went on back on the map.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GD.PrintErr("Events: " + string.Join(", ", _events.Select(e => e.GetType().Name)));
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task<Node> OpenCityMap()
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

        await Until(() => Last<SceneChangedEvent>(e => e.ScenePath.EndsWith("start_menu.tscn")), "the start menu");
        Publish(bus, new StoryImportRequestedEvent("skip", StoryFile));
        await Until(() => Last<StoryImportedEvent>(e => e.RequestId == "skip"), "the import");
        Publish(bus, new SceneChangeRequestedEvent(CityMap));
        return main;
    }

    private async Task<MapOptionsOfferedEvent> CheckDialogSkip(Node main)
    {
        await Until(() => Last<StoryLineEvent>(), "the first line", 30);
        await Until(() => Descendants(main).OfType<DialogSkipNode>().FirstOrDefault(), "the debug skip");
        await Frames(10); // The dialog comes into use with its first line.
        Check(Last<MapOptionsOfferedEvent>() is null, "the story is not on the map yet");

        var pressed = Godot.Time.GetTicksMsec();
        await Press(Key.Tab);
        var offered = await Until(() => Last<MapOptionsOfferedEvent>(), "the mission on the map", 30);
        var took = (Godot.Time.GetTicksMsec() - pressed) / 1000.0;

        Check(_events.OfType<DialogSkipRequestedEvent>().Count() == 1, "the skip is published once, for telemetry");
        Check(took < 3, $"the skip reached the map in {took:0.0} s, where reading takes well over 10 s");
        Check(offered.Options.Count == 1, $"the map offers the mission, found {string.Join(", ", offered.Options)}");

        var lines = _events.OfType<StoryLineEvent>().Select(line => line.Text.Trim()).ToList();
        Check(lines.Any(line => line.StartsWith("You step inside")), $"the skip picked the first choice, lines: {string.Join(" | ", lines)}");
        Check(!lines.Any(line => line.Contains("never reads")), "the skip never took the second choice");
        Check(lines.Any(line => line.StartsWith("\"High Garden.")), "every line before the mission was read");
        var choice = _events.OfType<StoryChoiceSelectedEvent>().ToList();
        Check(choice.Count == 1 && choice[0].Index == 0, $"one choice was picked, the first: {string.Join(", ", choice)}");
        return offered;
    }

    private async Task CheckDriveSkip(Node main, MapOptionsOfferedEvent offered)
    {
        var bus = main.GetNode<EventBusNode>("EventBus");
        Publish(bus, new MapOptionChosenEvent(offered.StoryId, offered.Turn, 0));
        await Until(() => Last<SceneChangedEvent>(e => e.ScenePath == Driving), "the driving scene", 30);
        await Until(() => Last<DriveRequestedEvent>(), "the drive request");
        await Until(() => Descendants(main).OfType<DriveSkipNode>().FirstOrDefault(), "the drive skip");
        await Frames(30);
        Check(Last<DriveFinishedEvent>() is null, "the drive is under way");

        var driving = _events.Count;
        await Press(Key.Tab);
        var skipped = await Until(() => Last<DriveSkippedEvent>(), "the skipped drive");
        var finished = await Until(() => Last<DriveFinishedEvent>(), "the drive's finish");
        Check(_events.IndexOf(skipped) < _events.IndexOf(finished), "the skip is published before the finish");
        Check(skipped.Target >= 3000f && skipped.Path < skipped.Target, $"the skip took the bike from {skipped.Path} m to the target {skipped.Target} m");
        Check(finished.DeadlineMet && finished.Elapsed < TimeSpan.FromSeconds(60), $"the drive finished in time: {finished}");
        Check(_events.Skip(driving).OfType<DriveArrivedEvent>().Count() == 1, "the drive arrived once");

        var returned = _events.Count;
        await Until(() => _events.Skip(returned).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == CityMap),
            "the city map again", 30);
        var line = await Until(() => _events.Skip(returned).OfType<StoryLineEvent>().FirstOrDefault(), "the line after the drive", 30);
        Check(line.Text.Trim() == "Made it to High Garden, on time.", $"the story went on with \"{line.Text.Trim()}\"");

        await Press(Key.Tab);
        Check(_events.Skip(returned).OfType<DriveSkippedEvent>().Count() == 0, "Tab on the map after the drive skips no drive");
    }

    private async Task Press(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        await Frames(2);
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
        await Frames(2);
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<T> Until<T>(Func<T?> found, string what, double seconds = 10) where T : class
    {
        var start = Godot.Time.GetTicksMsec();
        while (true)
        {
            if (found() is { } value)
                return value;
            if ((Godot.Time.GetTicksMsec() - start) / 1000.0 > seconds)
                throw new Exception($"Timed out waiting for {what}.");
            await Frames(1);
        }
    }

    private T? Last<T>(Func<T, bool>? match = null) where T : class, IDomainEvent =>
        _events.OfType<T>().LastOrDefault(e => match?.Invoke(e) ?? true);

    private static void Publish(EventBusNode bus, IDomainEvent value) =>
        bus.OnDomainEvent(new DomainEventDto { Value = value });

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
