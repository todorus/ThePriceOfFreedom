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
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Chapters.Nodes;
using InteractiveFiction.Dialog.Nodes;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Nodes;

/// <summary>
/// Plays <c>chapter_story.ink.json</c> on the real city map, through the main scene: the chapter screen shows the
/// chapter's line and title, records each character's power at the chapter's start and holds the story until its
/// animation is over; the power shift screen reads the power, fills each bar from the start to now, and holds the
/// choice after it until it is over; then the story goes on. Run it twice: with the scenes' connections as they are,
/// and, given <c>-- --deferred</c>, with every connection of the screens and the dialog's presenter deferred. With a display, it saves the screens
/// as PNGs in <c>CHAPTER_CAPTURE_DIR</c> (default <c>/tmp</c>). See <c>src/chapters/docs/chapters.md</c>.
/// </summary>
public partial class ChapterVerificationNode : Node
{
    private const string StoryFile = "res://tests/godot/chapter_story.ink.json";
    private const string CityMap = "res://scenes/city_map.tscn";

    private readonly List<(IDomainEvent Event, ulong At)> _events = [];

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            // One pass per run: the story service is an autoload, wired to the first main scene's bus only.
            var deferred = OS.GetCmdlineUserArgs().Contains("--deferred");
            await Verify(deferred);
            GD.Print($"CHAPTER VERIFICATION PASSED ({(deferred ? "deferred" : "direct")} connections): the chapter screen showed its line and title, recorded the power at the chapter's start and held the story for its animation; the power shift filled every bar from the start to now and held the choice after it.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GD.PrintErr("Events: " + string.Join(", ", _events.Select(e => e.Event.GetType().Name)));
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task Verify(bool deferred)
    {
        var pass = deferred ? "deferred" : "direct";
        var main = VerificationScene.Load("res://scenes/main.tscn").Instantiate();
        var bus = main.GetNode<EventBusNode>("EventBus");
        var switcher = main.GetNode<SceneSwitcherNode>("SceneSwitcher");
        bus.DomainEvent += dto => _events.Add((dto.Value, Time.GetTicksMsec()));
        switcher.SceneLoaded += root =>
        {
            foreach (var story in Descendants(root).OfType<StoryNode>())
                story.PlaysImportedStory = true;
            foreach (var chapterScreen in Descendants(root).OfType<ChapterScreenNode>())
                chapterScreen.Characters = new Godot.Collections.Array<CharacterResource>
                {
                    GD.Load<CharacterResource>("res://content/characters/Heiress/heiress.tres"),
                    GD.Load<CharacterResource>("res://content/characters/Treasurer/treasurer.tres"),
                    GD.Load<CharacterResource>("res://content/characters/Shepard/shepard.tres"),
                };
            if (!deferred || root.SceneFilePath != CityMap)
                return;
            foreach (var screen in Descendants(root).OfType<StoryScreenNode>())
                Defer(screen);
            foreach (var presenter in Descendants(root).OfType<DialogNode>())
                Defer(presenter, recurse: false);
        };
        AddChild(main);

        await Until(() => Last<SceneChangedEvent>(e => e.ScenePath.EndsWith("start_menu.tscn")), "the start menu");
        Publish(bus, new StoryImportRequestedEvent($"verify-{pass}", StoryFile));
        var imported = await Until(() => Last<StoryImportedEvent>(e => e.RequestId == $"verify-{pass}"), "the import");
        Publish(bus, new SceneChangeRequestedEvent(CityMap));

        // The chapter opens.
        var chapter = await Until(() => Last<StoryScreenShownEvent>(e => e.Screen is ChapterHeading), "the chapter screen", 30);
        var chapterShown = At(chapter);
        Check(chapter.StoryId == imported.StoryId, $"The chapter is of story {chapter.StoryId}.");
        Check(chapter.Screen.Equals(new ChapterHeading(7, "The Verification")), $"The chapter read as {chapter.Screen}.");
        Check(!_events.Any(e => e.Event is StoryLineEvent line && line.Turn == chapter.Turn && SeenAsLine(main, line)),
            "The chapter's line was also shown in the dialog.");
        var chapterScreen = Descendants(main).OfType<ChapterScreenNode>().Single();
        await Seconds(2.4);
        Check(chapterScreen.Visible, "The chapter screen is not shown.");
        var heading = chapterScreen.GetNode<Label>("Center/Lines/Chapter");
        var title = chapterScreen.GetNode<Label>("Center/Lines/Title");
        Check(heading.Text == "CHAPTER 7" && title.Text == "The Verification",
            $"The chapter screen reads \"{heading.Text}\" / \"{title.Text}\".");
        Check(heading.Modulate.A > 0.99f && title.Modulate.A > 0.99f,
            $"The lines have not faded in by 2.4 s: {heading.Modulate.A}, {title.Modulate.A}.");
        Capture($"chapter-screen-{pass}");

        // It records the power at the chapter's start, and holds the story until its animation is over.
        var write = await Until(() => Last<StoryVariablesWriteRequestedEvent>(), "the chapter's record");
        Check(write.Values.Count == 3 && write.Values.All(pair => pair.Key.EndsWith("_power_at_chapter_start") && (int)pair.Value == 33),
            $"The chapter recorded {string.Join(", ", write.Values)}.");
        await Until(() => Last<StoryVariablesWrittenEvent>(e => e.RequestId == write.RequestId), "the record written");
        var chapterDone = await Until(() => Last<StoryScreenFinishedEvent>(e => e.Turn == chapter.Turn), "the chapter screen's end", 10);
        var chapterContinued = await Until(() => Last<StoryContinueRequestedEvent>(e => e.Turn == chapter.Turn), "the story going on");
        Check(At(chapterContinued) - chapterShown >= 4000,
            $"The story went on {At(chapterContinued) - chapterShown} ms after the chapter opened, before its animation ended.");
        Check(!chapterScreen.Visible, "The chapter screen is still shown once done.");

        // The power shifts, and the choice after it waits for the screen.
        var presenter = Descendants(main).OfType<DialogNode>().Single();
        ulong? choicesShown = null;
        presenter.ChoicesShown += (_, _) => choicesShown ??= Time.GetTicksMsec();
        var shift = await Until(() => Last<StoryScreenShownEvent>(e => e.Screen is PowerShift), "the power shift", 30);
        var shiftShown = At(shift);
        var read = await Until(() => Last<StoryVariablesReadEvent>(e => e.RequestId.Contains(":read:" + shift.Turn + ":")), "the power read");
        Check((int)read.Values["heiress_power"]! == 43 && (int)read.Values["treasurer_power"]! == 28 && (int)read.Values["shepard_power"]! == 28,
            $"The power read is {string.Join(", ", read.Values)}.");
        Check(read.Values.Where(pair => pair.Key.EndsWith("_at_chapter_start")).All(pair => (int)pair.Value! == 33),
            $"The power at the chapter's start read is {string.Join(", ", read.Values)}.");
        var shiftScreen = Descendants(main).OfType<PowerShiftScreenNode>().Single();
        var entries = Descendants(shiftScreen).OfType<CharacterPowerEntryNode>().ToList();
        Check(entries.Count == 3, $"The power shift shows {entries.Count} characters.");
        Check(entries.All(entry => entry.GetNode<TextureRect>("Image").Texture is not null), "A character is shown without an image.");
        await Seconds(1.6);
        var midway = entries.Select(entry => entry.GetNode<ProgressBar>("Bar").Value).ToList();
        Capture($"power-shift-filling-{pass}");
        await Seconds(1.6);
        var bars = entries.Select(entry => entry.GetNode<ProgressBar>("Bar").Value).ToList();
        Check(shiftScreen.Visible, "The power shift screen is not shown.");
        Check(bars.Zip([43.0, 28.0, 28.0]).All(pair => Math.Abs(pair.First - pair.Second) < 0.01),
            $"The bars ended at {string.Join(", ", bars)}, not 43, 28, 28.");
        // Midway through the fill, each bar is between the power at the chapter's start and the power now.
        Check(midway.Zip(bars).All(pair => Math.Min(33, pair.Second) + 0.01 < pair.First && pair.First < Math.Max(33, pair.Second) - 0.01),
            $"The bars were not on their way from 33 midway: {string.Join(", ", midway)}.");
        Capture($"power-shift-{pass}");
        Check(choicesShown is null, "The choice after the power shift was shown while the screen is on.");

        var shiftDone = await Until(() => Last<StoryScreenFinishedEvent>(e => e.Turn == shift.Turn), "the power shift's end", 10);
        Check(At(shiftDone) - shiftShown >= 4500, $"The power shift ended {At(shiftDone) - shiftShown} ms after it opened.");
        var choices = await Until(() => choicesShown, "the choice after the power shift");
        // The bus records an event once every consumer had it, so the choice the dialog shows on the screen's end is
        // recorded before that end: the time since the screen opened shows it waited.
        Check(choices - shiftShown >= 4500, $"The choice was shown {choices - shiftShown} ms after the power shift opened, before it was done.");
        Check(!_events.Any(e => e.Event is StoryContinueRequestedEvent c && c.Turn == shift.Turn),
            "The story was asked to go on from the power shift, which waits for a choice.");

        Publish(bus, new StoryChoiceSelectedEvent(shift.StoryId, shift.Turn, 0));
        var after = await Until(() => Last<StoryLineEvent>(e => e.Text == "After the shift."), "the line after the shift", 10);
        Check(after.StoryId == imported.StoryId, $"Story {after.StoryId} went on.");

        // Every screen ends the dialogue: what comes after it starts on an empty column, with none of what came before.
        await Until(() => ColumnLines(main).Any(text => text.Contains("After the shift.")) ? "shown" : null,
            "the line after the shift in the dialog", 10);
        var column = ColumnLines(main);
        Check(!column.Any(text => text.Contains("Power moves.")),
            $"The dialog still shows the line from before the power shift: {string.Join(" | ", column)}.");
        // Telemetry shows the new dialogue: the dialog withdraws the map's options as each one starts.
        var events = _events.Select(e => e.Event).ToList();
        var withdrawnAfterShift = events.Skip(events.IndexOf(shift)).OfType<InteractiveFiction.Locations.Events.MapOptionsWithdrawnEvent>().Any();
        Check(withdrawnAfterShift, "No new dialogue started after the power shift: no MapOptionsWithdrawnEvent followed it.");
        await Until(() => Last<StoryEndedEvent>(), "the end", 30);
    }

    private static bool SeenAsLine(Node main, StoryLineEvent line) =>
        Descendants(main).OfType<RichTextLabel>().Any(label => label.Text.Contains("CHAPTER 7"));

    /// <summary>The text of every line the dialog's column holds now.</summary>
    private static List<string> ColumnLines(Node main) =>
        Descendants(main).OfType<DialogColumnNode>()
            .SelectMany(column => column.GetChildren().OfType<RichTextLabel>())
            .Select(label => label.GetParsedText())
            .ToList();

    /// <summary>Makes every scene connection of <paramref name="node"/>'s signals, and its descendants', deferred.</summary>
    private static void Defer(Node node, bool recurse = true)
    {
        var nodes = recurse ? Descendants(node).Prepend(node) : [node];
        foreach (var each in nodes)
        {
            foreach (var signal in each.GetSignalList())
            {
                var name = signal["name"].AsStringName();
                foreach (var connection in each.GetSignalConnectionList(name))
                {
                    var callable = connection["callable"].AsCallable();
                    var flags = connection["flags"].AsUInt32();
                    // Only the connections the scene makes: not engine-internal ones, nor C# event handlers.
                    if ((flags & (uint)ConnectFlags.Persist) == 0 || (flags & (uint)ConnectFlags.Deferred) != 0)
                        continue;
                    if (!IsInstanceValid(callable.Target))
                    {
                        // A connection with bound arguments, such as Opened → AnimationPlayer.play("open"), reaches C#
                        // without its target, so it cannot be made again here: it stays as it is.
                        GD.Print($"Left {each.Name}.{name} as it is: its arguments are bound.");
                        continue;
                    }
                    each.Disconnect(name, callable);
                    each.Connect(name, callable, flags | (uint)ConnectFlags.Deferred);
                    GD.Print($"Deferred {each.Name}.{name} -> {callable.Method}");
                }
            }
        }
    }

    private void Capture(string name)
    {
        if (DisplayServer.GetName() == "headless")
            return;
        var directory = OS.GetEnvironment("CHAPTER_CAPTURE_DIR");
        var path = $"{(string.IsNullOrEmpty(directory) ? "/tmp" : directory)}/{name}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Saved {path}");
    }

    private ulong At(IDomainEvent domainEvent) => _events.Last(e => ReferenceEquals(e.Event, domainEvent)).At;

    private T? Last<T>(Func<T, bool>? match = null) where T : class, IDomainEvent =>
        _events.Select(e => e.Event).OfType<T>().LastOrDefault(e => match?.Invoke(e) ?? true);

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

    private async Task<ulong> Until(Func<ulong?> find, string what, double seconds = 10)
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

    private async Task Seconds(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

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
