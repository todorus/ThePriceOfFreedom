#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.EventBus.Nodes;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;
using InteractiveFiction.Menu.Events;
using InteractiveFiction.Menu.Nodes;
using InteractiveFiction.Story.Events;

/// <summary>
/// Plays a drive's deadline through the real main scene and driving scene. It lets the time run out and checks that
/// the drive fails: the simulation slows to a pause, FAILURE shows with Restart focused, the pause menu no longer
/// opens, and neither the debug skip nor the bike crossing the finish completes the drive or moves on. Then it presses
/// Restart, which starts the same drive over, completes that one in time, and checks that COMPLETED shows without the
/// failure's buttons and that the drive goes on as ever. Last, it fails a drive again and presses Exit to main menu.
/// See <c>src/driving/docs/driving.md</c>.
/// </summary>
public partial class DeadlineVerificationNode : Node
{
    private const string Driving = "res://scenes/driving/driving.tscn";
    private const string StartMenu = "res://scenes/start_menu.tscn";
    private static readonly DriveRequestedEvent Request = new(3000, TimeLimit: TimeSpan.FromSeconds(3));

    private readonly List<IDomainEvent> _events = [];

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            var main = VerificationScene.Load("res://scenes/main.tscn").Instantiate();
            var bus = main.GetNode<EventBusNode>("EventBus");
            bus.DomainEvent += dto => _events.Add(dto.Value);
            AddChild(main);
            await Until(() => Last<SceneChangedEvent>(e => e.ScenePath == StartMenu), "the start menu", 30);

            Publish(bus, new SceneChangeRequestedEvent(Driving, Request));
            var failed = await CheckFailure(main);
            var restarted = await CheckRestart(failed);
            await CheckCompleted(main, restarted);

            Publish(bus, new SceneChangeRequestedEvent(Driving, Request));
            failed = await CheckFailure(main);
            await CheckExit(failed);

            GD.Print("DEADLINE VERIFICATION PASSED: the time running out failed the drive, slowed it to a pause with FAILURE shown and the pause menu locked, and nothing finished it; Restart drove it again, which completed in time with COMPLETED shown and went on; Exit to main menu left a failed drive for the start menu.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GD.PrintErr("Events: " + string.Join(", ", _events.Select(e => e.GetType().Name)));
            VerificationExit.Quit(this, 1);
        }
    }

    private sealed record Failed(int From, DriveResultNode Result, Node Scene);

    private async Task<Failed> CheckFailure(Node main)
    {
        var from = _events.Count;
        await Until(() => _events.Skip(from).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == Driving), "the driving scene", 30);
        var scene = await Until(() => Descendants(main).OfType<DrivingNode>().FirstOrDefault(n => !n.IsQueuedForDeletion()), "the driving root");
        var clock = Descendants(scene).OfType<DriveClockNode>().Single();
        var arrival = Descendants(scene).OfType<ArrivalNode>().Single();
        var result = Descendants(scene).OfType<DriveResultNode>().Single();
        var pause = Descendants(scene).OfType<PauseMenuNode>().Single();
        var completed = result.GetNode<Control>("Completed");
        var failure = result.GetNode<Control>("Failure");
        var restart = result.GetNode<Button>("Failure/Center/Dialog/Restart");

        await Until(() => _events.Skip(from).OfType<DriveRequestedEvent>().FirstOrDefault(), "the drive request");
        Check(clock.State == RaceState.Driving && !failure.Visible && !completed.Visible, "the drive is under way, nothing shown");

        var expired = await Until(() => _events.Skip(from).OfType<DriveTimeExpiredEvent>().FirstOrDefault(), "the time to run out", 15);
        await Frames(2);
        Check(expired.Limit == Request.TimeLimit, $"the time ran out on the drive's limit: {expired}");
        Check(clock.State == RaceState.Failed && arrival.Outcome == RaceState.Failed && result.State == RaceState.Failed,
            $"the race failed (clock {clock.State}, arrival {arrival.Outcome}, result {result.State})");
        Check(failure.Visible && !completed.Visible, "FAILURE shows, COMPLETED does not");
        Check(GetViewport().GuiGetFocusOwner() == restart, $"Restart has the focus, not {GetViewport().GuiGetFocusOwner()?.Name}");
        Check(_events.Skip(from).OfType<PauseLockRequestedEvent>().Count() == 1 && pause.Locked, "the pause menu is locked");

        await Until(() => Engine.TimeScale == 0 ? "paused" : null, "the slow-down to a pause", 10);
        Check(arrival.GetNode<CanvasItem>("Fade").Visible is false, "the failure does not fade");

        var afterFailure = _events.Count;
        await Press(Key.Escape);
        Check(!GetTree().Paused && !_events.Skip(afterFailure).OfType<GamePausedEvent>().Any(), "Esc does not pause a failed drive");
        await Press(Key.Tab);
        Check(!_events.Skip(afterFailure).OfType<DriveSkippedEvent>().Any(), "Tab skips no failed drive");
        clock.OnBikeMoved(Vector3.Zero, 1_000_000f);
        await Frames(10);
        Check(!_events.Skip(from).OfType<DriveFinishedEvent>().Any(), "a failed drive never finishes");
        Check(!_events.Skip(from).OfType<DriveArrivedEvent>().Any(), "a failed drive never arrives");
        Check(clock.State == RaceState.Failed && !completed.Visible, "crossing the finish late leaves the drive failed");
        Check(!_events.Skip(afterFailure).OfType<SceneChangeRequestedEvent>().Any(), "a failed drive waits for the player");
        Check(!_events.Skip(from).OfType<StoryVariablesSetRequestedEvent>().Any(), "the story is not told an outcome");
        return new Failed(from, result, scene);
    }

    private async Task<int> CheckRestart(Failed failed)
    {
        var pressed = _events.Count;
        var restart = failed.Result.GetNode<Button>("Failure/Center/Dialog/Restart");
        restart.EmitSignal(BaseButton.SignalName.Pressed);
        restart.EmitSignal(BaseButton.SignalName.Pressed);
        var changes = _events.Skip(pressed).OfType<SceneChangeRequestedEvent>().ToList();
        Check(changes.Count == 1, $"Restart asks for one scene change, asked {changes.Count}");
        Check(changes[0].ScenePath == Driving && Equals(changes[0].Argument, Request),
            $"Restart drives the same drive again: {changes[0]}");
        await Until(() => _events.Skip(pressed).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == Driving), "the restarted drive", 30);
        Check(Engine.TimeScale == 1, $"the restarted drive runs at full speed ({Engine.TimeScale})");
        return pressed;
    }

    private async Task CheckCompleted(Node main, int from)
    {
        await Until(() => _events.Skip(from).OfType<DriveRequestedEvent>().FirstOrDefault(), "the restarted drive's request");
        var scene = await Until(() => Descendants(main).OfType<DrivingNode>().FirstOrDefault(n => !n.IsQueuedForDeletion()), "the driving root");
        var result = Descendants(scene).OfType<DriveResultNode>().Single();
        var pause = Descendants(scene).OfType<PauseMenuNode>().Single();
        await Until(() => Descendants(scene).OfType<DriveSkipNode>().FirstOrDefault(), "the drive skip");
        await Frames(2);
        Check(!pause.Locked, "the restarted drive's pause menu opens again");

        await Press(Key.Tab);
        var finished = await Until(() => _events.Skip(from).OfType<DriveFinishedEvent>().FirstOrDefault(), "the drive's finish");
        await Frames(2);
        Check(finished.DeadlineMet && finished.Elapsed < Request.TimeLimit, $"the drive finished in time: {finished}");
        Check(result.State == RaceState.Completed, $"the race is completed ({result.State})");
        Check(result.GetNode<Control>("Completed").Visible && !result.GetNode<Control>("Failure").Visible,
            "COMPLETED shows, without the failure's buttons");
        Check(_events.Skip(from).OfType<DriveArrivedEvent>().Count() == 1, "the drive arrived once");

        // The arrival plays out for longer than the time that was left: the clock has stopped, so it never runs out.
        await Until(() => _events.Skip(from).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == StartMenu),
            "the completed drive going on to its next scene", 30);
        Check(!_events.Skip(from).OfType<DriveTimeExpiredEvent>().Any(), "the time running out after the finish fails nothing");
        Check(Engine.TimeScale == 1, $"the start menu runs at full speed ({Engine.TimeScale})");
    }

    private async Task CheckExit(Failed failed)
    {
        var pressed = _events.Count;
        failed.Result.GetNode<Button>("Failure/Center/Dialog/Exit").EmitSignal(BaseButton.SignalName.Pressed);
        var changes = _events.Skip(pressed).OfType<SceneChangeRequestedEvent>().ToList();
        Check(changes.Count == 1 && changes[0].ScenePath == StartMenu && changes[0].Argument is null,
            $"Exit to main menu asks for the start menu: {string.Join(", ", changes)}");
        await Until(() => _events.Skip(pressed).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == StartMenu), "the start menu", 30);
        Check(Engine.TimeScale == 1, $"the start menu runs at full speed ({Engine.TimeScale})");
        Check(!_events.Skip(failed.From).OfType<DriveFinishedEvent>().Any(), "the failed drive never finished");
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
