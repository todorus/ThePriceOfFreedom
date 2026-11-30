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
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Conversations.Events;
using InteractiveFiction.Dialog.Nodes;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Missions.Events;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Nodes;
using InteractiveFiction.World.Events;

/// <summary>
/// Plays a mission through the real main scene: it imports <c>mission_story.ink.json</c>, opens the city map, picks
/// the mission on the map, and checks that the story is suspended into the story service before the driving scene
/// opens, that the drive counts down the mission's time limit, that the drive returns to the city map once the bike
/// arrives, that the player was moved to the mission's destination before the story heard the outcome, and that the
/// story there goes on from the choice made rather than from its start, knowing it met the deadline. Then it picks the
/// conversation the story offers next, and checks the player is taken there before the story goes on. See
/// <c>src/missions/docs/missions.md</c> and <c>src/conversations/docs/conversations.md</c>.
/// </summary>
public partial class MissionVerificationNode : Node
{
    private const string StoryFile = "res://tests/godot/mission_story.ink.json";
    private const string CityMap = "res://scenes/city_map.tscn";
    private const string Driving = "res://scenes/driving/driving.tscn";
    private static readonly LocationId Start = new("garage");
    private static readonly LocationId Destination = new("high_garden");
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(1000);

    private readonly List<IDomainEvent> _events = [];

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            await Verify();
            GD.Print("MISSION VERIFICATION PASSED: the mission suspended the story, drove against its time limit, moved the player to its destination, came back to the city map and went on from the choice, on time; the conversation after it took the player home first.");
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
        // The city map plays its own story; this one plays the test story imported below. Set before the bus sets
        // the scene up, which it does deferred.
        switcher.SceneLoaded += root =>
        {
            foreach (var story in Descendants(root).OfType<StoryNode>())
                story.PlaysImportedStory = true;
        };
        AddChild(main);

        await Until(() => Last<SceneChangedEvent>(e => e.ScenePath.EndsWith("start_menu.tscn")), "the start menu");

        Publish(bus, new StoryImportRequestedEvent("verify", StoryFile));
        var imported = await Until(() => Last<StoryImportedEvent>(e => e.RequestId == "verify"), "the import");

        Publish(bus, new SceneChangeRequestedEvent(CityMap));
        var offered = await Until(() => Last<MapOptionsOfferedEvent>(), "the mission offered on the map", 30);
        Check(offered.StoryId == imported.StoryId, $"The map offers story {offered.StoryId}, not {imported.StoryId}.");
        Check(offered.Options.SequenceEqual([MapOption.Mission(0, Start, Destination, "Test drive")]),
            $"The map offers {string.Join(", ", offered.Options)}.");
        var before = _events.Count;

        Publish(bus, new MapOptionChosenEvent(offered.StoryId, offered.Turn, 0));
        await Until(() => Last<SceneChangedEvent>(e => e.ScenePath == Driving), "the driving scene", 30);

        // The bus re-emits an event once every consumer had it, so events published while it is delivered are
        // recorded before it: the request ids, not the order recorded, show the chain.
        var leaving = _events.Skip(before).ToList();
        var request = leaving.OfType<StorySuspendRequestedEvent>().Single();
        var suspended = leaving.OfType<StorySuspendedEvent>().Single();
        var stored = leaving.OfType<StorySuspensionStoredEvent>().Single();
        Check(suspended.RequestId == request.RequestId && stored.RequestId == request.RequestId,
            "The suspension's answers do not answer its request.");
        Check(request.StoryId == offered.StoryId && request.Turn == offered.Turn, $"Wrong suspension: {request}.");
        Check(request.Awaiting is { } awaiting && awaiting.SetEquals([MissionOutcome.DeadlineMet]),
            $"The suspension awaits {string.Join(", ", request.Awaiting ?? [])}, not {MissionOutcome.DeadlineMet}.");
        Check(suspended.Story.Awaiting.SetEquals([MissionOutcome.DeadlineMet]),
            "The suspended story does not await the mission's outcome.");
        Check(suspended.Story.Id == offered.StoryId && suspended.Story.Turn == offered.Turn,
            $"The story suspended as {suspended.Story.Id} at turn {suspended.Story.Turn}.");
        Check(!leaving.OfType<StoryChoiceSelectedEvent>().Any(), "The mission's choice was also selected in the story.");
        var mission = leaving.OfType<MissionChosenEvent>().Single();
        Check(mission.Destination == Destination && mission.Turn == offered.Turn, $"Wrong mission: {mission}.");
        Check(mission.Mission.TimeLimit == TimeLimit, $"The mission's time limit is {mission.Mission.TimeLimit}.");
        var change = leaving.OfType<SceneChangeRequestedEvent>().Single();
        Check(change.ScenePath == Driving, $"The mission opened {change.ScenePath}.");
        Check(change.Argument is DriveRequestedEvent { Distance: 3000f, ReturnScene: CityMap } drive && drive.TimeLimit == TimeLimit &&
              drive.Destination == Destination,
            $"The drive was asked for as {change.Argument}.");

        // The countdown shows, from just under the limit, and runs down frame by frame.
        var clock = await Until(() => Descendants(main).OfType<DriveClockNode>().FirstOrDefault(), "the drive clock");
        var shown = new List<string>();
        clock.TextChanged += text => shown.Add(text);
        await Until(() => Last<DriveRequestedEvent>(), "the drive request");
        await Frames(2);
        var colon = clock.GetNode<Label>("Time/Colon");
        var dot = clock.GetNode<Label>("Time/Dot");
        var milliseconds = clock.GetNode<Label>("Time/Milliseconds");
        var (colonX, dotX, millisecondsBefore) = (colon.GlobalPosition.X, dot.GlobalPosition.X, milliseconds.Text);
        await Frames(30);
        Check(milliseconds.Text != millisecondsBefore && Mathf.IsEqualApprox(colon.GlobalPosition.X, colonX) &&
              Mathf.IsEqualApprox(dot.GlobalPosition.X, dotX),
            $"The countdown's separators move as its digits change (':' at {colonX} then {colon.GlobalPosition.X}, " +
            $"'.' at {dotX} then {dot.GlobalPosition.X}, milliseconds '{millisecondsBefore}' then '{milliseconds.Text}').");
        Check(clock.Visible, "The countdown does not show on a drive with a time limit.");
        Check(shown.Count >= 10, $"The countdown changed only {shown.Count} times in 30 frames.");
        Check(shown.All(text => text.StartsWith("16:", StringComparison.Ordinal)),
            $"The countdown reads {string.Join(", ", shown.Take(5))}, not 16:…");
        Check(shown.SequenceEqual(shown.OrderDescending(StringComparer.Ordinal)) && shown.Distinct().Count() == shown.Count,
            $"The countdown does not run down: {string.Join(", ", shown.Take(10))}.");

        // Riding 3 km takes minutes: the clock is told the bike is there, as its Moved signal would. The clock completes
        // the race, and the arrival and the drive result follow its Completed signal.
        var arrival = await Until(() => Descendants(main).OfType<ArrivalNode>().FirstOrDefault(), "the arrival");
        var result = await Until(() => Descendants(main).OfType<DriveResultNode>().FirstOrDefault(), "the drive result");
        var arriving = _events.Count;
        clock.OnBikeMoved(Vector3.Zero, 3100f);
        await Until(() => Last<DriveArrivedEvent>(), "the arrival");
        Check(clock.State == RaceState.Completed && arrival.Outcome == RaceState.Completed && result.State == RaceState.Completed,
            $"The race is completed (clock {clock.State}, arrival {arrival.Outcome}, result {result.State}).");
        var finished = await Until(() => Last<DriveFinishedEvent>(), "the drive's finish");
        Check(finished.DeadlineMet && finished.Limit == TimeLimit && finished.Elapsed < TimeSpan.FromSeconds(10),
            $"The drive finished as {finished}.");
        Check(!_events.OfType<DriveTimeExpiredEvent>().Any(), "The time ran out on a 1000 s limit.");
        var outcome = await Until(() => _events.Skip(arriving).OfType<StoryVariablesSetRequestedEvent>().FirstOrDefault(),
            "the mission's outcome");
        Check(outcome.Values.Count == 1 && outcome.Values[MissionOutcome.DeadlineMet] is true,
            $"The outcome set is {string.Join(", ", outcome.Values)}.");
        // The player is moved to the destination, and the world's owner answered the move. (The bus records an event
        // after those published while it is delivered, so the order recorded cannot show which came first.)
        var completing = _events.Skip(arriving).ToList();
        var move = completing.OfType<WorldChangeRequestedEvent>().Single();
        var moved = completing.OfType<WorldStateChangedEvent>().Single(e => e.RequestId == move.RequestId);
        Check(PlayerLocation(moved) == Destination, $"The mission left the player at {PlayerLocation(moved)}.");
        var taken = await Until(() => _events.OfType<StoryVariablesSetEvent>().FirstOrDefault(e => e.RequestId == outcome.RequestId),
            "the story taking the outcome");
        Check(taken.StoryId == offered.StoryId, $"Story {taken.StoryId} took the outcome.");
        var returned = _events.Count;
        await Until(() => _events.Skip(returned).OfType<SceneChangedEvent>().FirstOrDefault(e => e.ScenePath == CityMap),
            "the way back to the city map", 30);

        var line = await Until(() => _events.Skip(returned).OfType<StoryLineEvent>().FirstOrDefault(), "the next line", 30);
        Check(line.StoryId == imported.StoryId, $"The city map came back with story {line.StoryId}.");
        Check(line.Text == "Made it to High Garden, ride 1, on time.", $"The story went on with \"{line.Text}\".");
        Check(line.Turn > offered.Turn, $"The line's turn {line.Turn} is not after the mission's {offered.Turn}.");
        // The journey ended the dialogue: back on the map, the dialog shows none of what came before the drive.
        await Until(() => ColumnLines().Any(text => text.Contains("Made it to High Garden")) ? "shown" : null,
            "the line after the drive in the dialog", 30);
        Check(!ColumnLines().Any(text => text.Contains("Ready to ride.")),
            $"The dialog still shows the line from before the drive: {string.Join(" | ", ColumnLines())}.");
        var source = _events.Skip(returned).OfType<StorySourceAnsweredEvent>().Single();
        Check(source.Suspended?.Id == imported.StoryId, "The service did not hand the suspended story back.");
        Check(source.Suspended?.Variables.GetValueOrDefault(MissionOutcome.DeadlineMet) is true,
            "The suspended story came back without the mission's outcome.");
        // The conversation after it: the player is taken home before the story goes on.
        var next = await Until(() => _events.Skip(returned).OfType<MapOptionsOfferedEvent>().FirstOrDefault(),
            "the conversation offered on the map", 30);
        Check(next.Options.SequenceEqual([MapOption.Conversation(0, Start, "Back to the garage")]),
            $"The map offers {string.Join(", ", next.Options)}.");
        var talking = _events.Count;
        Publish(bus, new MapOptionChosenEvent(next.StoryId, next.Turn, 0));
        var home = await Until(() => _events.Skip(talking).OfType<StoryLineEvent>().FirstOrDefault(), "the line at home", 30);
        Check(home.Text == "Home again.", $"The story went on with \"{home.Text}\".");
        // So did the walk home: the dialog shows only the new dialogue.
        await Until(() => ColumnLines().Any(text => text.Contains("Home again.")) ? "shown" : null,
            "the line at home in the dialog", 30);
        Check(!ColumnLines().Any(text => text.Contains("Made it to High Garden")),
            $"The dialog still shows the line from before the conversation: {string.Join(" | ", ColumnLines())}.");
        var going = _events.Skip(talking).ToList();
        var walk = going.OfType<WorldChangeRequestedEvent>().First();
        var arrived = going.OfType<WorldStateChangedEvent>().Single(e => e.RequestId == walk.RequestId);
        var selected = going.OfType<StoryChoiceSelectedEvent>().Single();
        Check(selected.Turn == next.Turn && selected.Index == 0, $"The conversation selected {selected}.");
        Check(going.OfType<ConversationChosenEvent>().Single().Conversation.Location == Start, "Wrong conversation picked.");
        Check(PlayerLocation(arrived) == Start, $"The conversation left the player at {PlayerLocation(arrived)}.");
        await Until(() => _events.Skip(talking).OfType<StoryEndedEvent>().FirstOrDefault(), "the end", 30);
    }

    /// <summary>The text of every line the dialog's column in the scene on show holds now.</summary>
    private List<string> ColumnLines() =>
        Descendants(this).OfType<DialogColumnNode>()
            .Where(column => column.IsInsideTree() && !column.IsQueuedForDeletion())
            .SelectMany(column => column.GetChildren().OfType<RichTextLabel>())
            .Select(label => label.GetParsedText())
            .ToList();

    private static LocationId? PlayerLocation(WorldStateChangedEvent state) =>
        state.World.PlayerCharacter() is { } player ? state.World.LocationNow(player.Id) : null;

    private T? Last<T>(Func<T, bool>? match = null) where T : class, IDomainEvent =>
        _events.OfType<T>().LastOrDefault(e => match?.Invoke(e) ?? true);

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
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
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
