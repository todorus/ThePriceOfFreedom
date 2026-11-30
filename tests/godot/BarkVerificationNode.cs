#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using Godot.Collections;
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Nodes;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Events;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;

/// <summary>
/// Checks the dialog's barks (see <c>src/dialog/docs/dialog-view.md#barks</c>): the city map carries the bark hookup,
/// the reporter has the placeholder library, every principal has their own barks as their bark sheet lists them, each
/// with its recordings, a principal's real bark plays one of them and leaves the dialog going, and a presenter wired to a
/// <see cref="DialogBarkNode"/>, synchronously and deferred, plays the variation a <c>#bark:</c> line names (clamped to the ones there are) or a random one, nothing
/// for narration, an unknown bark, a bark without clips or a line without one, and goes quiet when a new dialogue starts.
/// </summary>
public partial class BarkVerificationNode : Node
{
    private const string StoryId = "bark-verification";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            CheckCityMapHookup();
            CheckPlaceholderLibrary();
            CheckOwnBarks();
            await CheckRecordedBark(deferred: false);
            await CheckRecordedBark(deferred: true);
            await CheckPlayback(deferred: false);
            await CheckPlayback(deferred: true);
            GD.Print("BARK VERIFICATION PASSED: city map hookup, placeholder library on the reporter, every principal's own recorded barks, which play and keep the dialog going, variations named, clamped and random, narration, unknown, empty and untagged barks, new dialogue; synchronous and deferred.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private static void CheckCityMapHookup()
    {
        var map = VerificationScene.Load("res://scenes/city_map.tscn").Instantiate();
        try
        {
            var bark = map.GetNodeOrNull<DialogBarkNode>("Bark");
            Check(bark is not null, "The city map has no DialogBarkNode named Bark.");
            Check(bark!.CharacterRegistry is not null, "The city map's Bark has no character registry.");
            var presenter = map.GetNode<DialogNode>("Presenter");
            Check(Connected(presenter, DialogNode.SignalName.BarkRequested, bark, nameof(DialogBarkNode.OnBarkRequested)),
                "The city map's Presenter.BarkRequested is not connected to Bark.OnBarkRequested.");
            Check(Connected(presenter, DialogNode.SignalName.DialogueStarted, bark, nameof(DialogBarkNode.OnDialogueStarted)),
                "The city map's Presenter.DialogueStarted is not connected to Bark.OnDialogueStarted.");
        }
        finally
        {
            map.Free();
        }
    }

    private static bool Connected(GodotObject source, StringName signal, GodotObject target, string method)
    {
        foreach (var connection in source.GetSignalConnectionList(signal))
        {
            var callable = connection["callable"].AsCallable();
            if (callable.Target == target && callable.Method == method)
                return true;
        }
        return false;
    }

    /// <summary>The sets the placeholder wavs in <c>content/characters/_general/</c> form, by file name, and their sizes.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, int> Library = new()
    {
        ["alrighty_then"] = 2, ["another_time"] = 2, ["bye"] = 3, ["bye_bye"] = 2, ["bye_bye_now"] = 2, ["fair_well"] = 2,
        ["good_bye"] = 3, ["hello"] = 2, ["hey"] = 3, ["hi"] = 2, ["hiyah"] = 4, ["howdy"] = 1, ["is_that_so"] = 3,
        ["no"] = 3, ["thank_you"] = 3, ["thanks"] = 3, ["what_should_i_do"] = 1, ["what_to_do"] = 2,
        ["when_we_next_meet"] = 3,
    };

    /// <summary>The characters with barks of their own, by id, and the folder of their resource.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> Principals = new()
    {
        ["courier"] = "Courier", ["father"] = "Father", ["heiress"] = "Heiress", ["mechanic"] = "Mechanic",
        ["shepard"] = "Shepard", ["treasurer"] = "Treasurer",
    };

    private static CharacterRegistryResource Registry() =>
        GD.Load<CharacterRegistryResource>("res://content/characters/character_registry.tres");

    private static void CheckPlaceholderLibrary()
    {
        var registry = Registry();
        Check(registry.Characters.Count > 0, "The character registry holds no characters.");
        var others = registry.Characters.Where(character => !Principals.ContainsKey(character.Id)).ToArray();
        Check(others.Any(character => character.Id == "reporter"), "The character registry has no reporter.");
        foreach (var character in others)
        {
            Check(character.Barks.Count == Library.Count,
                $"'{character.Id}' has {character.Barks.Count} barks, not the {Library.Count} of the placeholder library.");
            foreach (var (id, count) in Library)
            {
                var bark = character.GetBark(id);
                Check(bark is not null, $"'{character.Id}' has no bark '{id}'.");
                Check(bark!.Clips.Count == count && bark.Clips.All(clip => clip is AudioStreamWav),
                    $"'{character.Id}''s bark '{id}' has {bark.Clips.Count} loaded clips, not {count}.");
            }
        }

        // Variations are in the order of their file names' numbers.
        var bye = registry.GetCharacter("reporter")!.GetBark("bye")!;
        for (var number = 1; number <= 3; number++)
            Check(bye.Clips[number - 1].ResourcePath == $"res://content/characters/_general/Bye {number}.wav",
                $"Variation {number} of 'bye' is {bye.Clips[number - 1].ResourcePath}.");
    }

    /// <summary>
    /// Every principal has exactly the barks of their <c>bark_sheets/barks.csv</c>, in its order, each in its own
    /// <c>barks/&lt;id&gt;.tres</c> beside the character, with its recordings loaded, in the order of their file numbers:
    /// <c>barks/audio/&lt;Folder&gt;_&lt;id&gt;_&lt;n&gt;.ogg</c>.
    /// </summary>
    private static void CheckOwnBarks()
    {
        var registry = Registry();
        foreach (var (id, folder) in Principals)
        {
            var character = registry.GetCharacter(id);
            Check(character is not null, $"The character registry has no '{id}'.");
            var sheet = ProjectSettings.GlobalizePath($"res://content/characters/{folder}/bark_sheets/barks.csv");
            var expected = System.IO.File.ReadAllLines(sheet).Skip(1).Where(line => line.Length > 0)
                .Select(line => line.Split(',')[0]).ToArray();
            var actual = character!.Barks.Select(bark => bark.Id).ToArray();
            Check(actual.SequenceEqual(expected),
                $"'{id}' has the barks [{string.Join(", ", actual)}], not the [{string.Join(", ", expected)}] of {sheet}.");
            foreach (var bark in character.Barks)
            {
                var path = $"res://content/characters/{folder}/barks/{bark.Id}.tres";
                Check(bark.ResourcePath == path, $"'{id}''s bark '{bark.Id}' is {bark.ResourcePath}, not {path}.");
                Check(bark.Clips.Count > 0, $"'{id}''s bark '{bark.Id}' has no recordings.");
                for (var number = 1; number <= bark.Clips.Count; number++)
                {
                    var clip = bark.Clips[number - 1];
                    var clipPath = $"res://content/characters/{folder}/barks/audio/{folder}_{bark.Id}_{number}.ogg";
                    Check(clip is AudioStreamOggVorbis && clip.ResourcePath == clipPath,
                        $"Variation {number} of '{id}''s bark '{bark.Id}' is {clip?.ResourcePath ?? "not loaded"}, not {clipPath}.");
                }
            }
        }
    }

    /// <summary>
    /// A line tagged with a principal's real bark plays one of its recordings, and the dialog shows it and the line
    /// after it as usual.
    /// </summary>
    private async Task CheckRecordedBark(bool deferred)
    {
        var presenter = new DialogNode { Name = "Presenter" };
        var bark = new DialogBarkNode { Name = "Bark", CharacterRegistry = Registry(), Seed = 7 };
        AddChild(presenter);
        AddChild(bark);
        var flags = deferred ? (uint)ConnectFlags.Deferred : 0u;
        presenter.Connect(DialogNode.SignalName.BarkRequested, new Callable(bark, nameof(DialogBarkNode.OnBarkRequested)), flags);
        presenter.Connect(DialogNode.SignalName.DialogueStarted, new Callable(bark, nameof(DialogBarkNode.OnDialogueStarted)), flags);
        var shown = new List<int>();
        var requested = new List<int>();
        presenter.LineShown += (turn, _) => shown.Add(turn);
        presenter.BarkRequested += (turn, _) => requested.Add(turn);
        var label = deferred ? "deferred" : "synchronous";

        try
        {
            var world = new GameWorld(typeof(Character))
                .Set(new Character(new CharacterId("shepard"), "Shepard", ImmutableList<LocationId?>.Empty));
            presenter.OnDomainEvent(new DomainEventDto { Value = new WorldStateChangedEvent(world, 0, null) });

            var shepard = Registry().GetCharacter("shepard")!;
            var yell = shepard.GetBark("no_need_to_yell")!.Clips;
            var sit = shepard.GetBark("sit_down")!.Clips;

            Line(presenter, 1, "SHEPARD: \"Now there, no need to yell.\"", "bark: no_need_to_yell");
            await Frames(2);
            Check(requested.Contains(1), $"{label}: the recorded bark was not requested.");
            Check(bark.Playing && yell.Contains(bark.Stream), $"{label}: 'no_need_to_yell' does not play one of its recordings.");

            Line(presenter, 2, "SHEPARD: \"Sit down.\"", "bark: sit_down");
            await Frames(2);
            Check(shown.Contains(1) && shown.Contains(2), $"{label}: the dialog did not go on past a recorded bark (shown: {string.Join(", ", shown)}).");
            Check(bark.Playing && sit.Contains(bark.Stream), $"{label}: 'sit_down' does not play one of its recordings.");
        }
        finally
        {
            presenter.QueueFree();
            bark.QueueFree();
            await Frames(1);
        }
    }

    private async Task CheckPlayback(bool deferred)
    {
        AudioStreamWav[] byes = [Clip(), Clip(), Clip()];
        var laugh = Clip();
        var shepard = new CharacterResource { Id = "shepard", Name = "Shepard" };
        shepard.Barks = new Array<AudioBarkResource>
        {
            new() { Id = "bye", Clips = new Array<AudioStream>(byes) },
            new() { Id = "laugh", Clips = new Array<AudioStream> { laugh } },
            new() { Id = "silent" },
        };
        var registry = new CharacterRegistryResource { Characters = new Array<CharacterResource> { shepard } };

        var presenter = new DialogNode { Name = "Presenter" };
        var bark = new DialogBarkNode { Name = "Bark", CharacterRegistry = registry, Seed = 7 };
        AddChild(presenter);
        AddChild(bark);
        var flags = deferred ? (uint)ConnectFlags.Deferred : 0u;
        presenter.Connect(DialogNode.SignalName.BarkRequested, new Callable(bark, nameof(DialogBarkNode.OnBarkRequested)), flags);
        presenter.Connect(DialogNode.SignalName.DialogueStarted, new Callable(bark, nameof(DialogBarkNode.OnDialogueStarted)), flags);
        var label = deferred ? "deferred" : "synchronous";
        var shown = new List<int>();
        presenter.LineShown += (turn, _) => shown.Add(turn);

        async Task Plays(int turn, string tag, AudioStream expected, string what)
        {
            Line(presenter, turn, "SHEPARD: \"Well.\"", tag);
            await Frames(2);
            Check(bark.Stream == expected && bark.Playing, $"{label}: '{tag}' does not play {what}.");
        }

        try
        {
            var world = new GameWorld(typeof(Character))
                .Set(new Character(new CharacterId("shepard"), "Shepard", ImmutableList<LocationId?>.Empty));
            presenter.OnDomainEvent(new DomainEventDto { Value = new WorldStateChangedEvent(world, 0, null) });

            await Plays(1, "bark: bye-2", byes[1], "the second variation");
            await Plays(2, "bark: bye-1", byes[0], "the first variation");
            await Plays(3, "bark: bye-3", byes[2], "the third variation");
            await Plays(4, "bark: bye-0", byes[0], "the first variation, clamped");
            await Plays(5, "bark: bye-9", byes[2], "the last variation, clamped");
            await Plays(6, "BARK: Laugh", laugh, "the laugh, whatever its capitalisation");

            var picked = new HashSet<AudioStream>();
            for (var turn = 10; turn < 40; turn++)
            {
                Line(presenter, turn, "SHEPARD: \"Bye.\"", "bark: bye");
                await Frames(2);
                Check(bark.Playing && byes.Contains(bark.Stream), $"{label}: 'bark: bye' does not play one of its variations.");
                picked.Add(bark.Stream);
            }
            Check(picked.Count == 3, $"{label}: 30 random byes played {picked.Count} of the 3 variations.");

            await Plays(40, "bark: laugh", laugh, "the laugh");

            Line(presenter, 41, "SHEPARD: \"Quietly.\"", "bark: never_recorded");
            await Frames(2);
            Check(bark.Stream == laugh, $"{label}: an unknown bark changed what plays.");

            Line(presenter, 42, "SHEPARD: \"Hush.\"", "bark: silent");
            await Frames(2);
            Check(bark.Stream == laugh, $"{label}: a bark without clips changed what plays.");
            Line(presenter, 43, "SHEPARD: \"And on.\"");
            await Frames(2);
            Check(shown.Contains(42) && shown.Contains(43), $"{label}: the dialog did not go on past a bark without clips (shown: {string.Join(", ", shown)}).");

            Line(presenter, 44, "The lab hums.", "bark: bye");
            await Frames(2);
            Check(bark.Stream == laugh, $"{label}: narration barked.");

            Line(presenter, 45, "SHEPARD: \"No bark.\"");
            await Frames(2);
            Check(bark.Stream == laugh, $"{label}: a line without a bark tag barked.");

            bark.Stop();
            await Plays(46, "bark: bye-1", byes[0], "again after it stopped");
            bark.OnDialogueStarted();
            await Frames(1);
            Check(!bark.Playing, $"{label}: a new dialogue did not silence the bark.");
        }
        finally
        {
            presenter.QueueFree();
            bark.QueueFree();
            await Frames(1);
        }
    }


    private static void Line(DialogNode presenter, int turn, string text, params string[] tags) =>
        presenter.OnDomainEvent(new DomainEventDto
        {
            Value = new StoryLineEvent(StoryId, turn, text, tags.ToImmutableList(), CanContinue: true),
        });

    /// <summary>A second of silence: long enough to still play when it is checked.</summary>
    private static AudioStreamWav Clip() => new()
    {
        Format = AudioStreamWav.FormatEnum.Format8Bits,
        MixRate = 8000,
        Data = new byte[8000],
    };

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
