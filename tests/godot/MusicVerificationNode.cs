#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.EventBus.Nodes;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Music.Authoring;
using InteractiveFiction.Music.Events;
using InteractiveFiction.Music.Models;
using InteractiveFiction.Music.Nodes;
using InteractiveFiction.Story.Events;

/// <summary>
/// Checks the music (see <c>src/music/docs/music.md</c> and <c>location-music.md</c>). The <c>Music</c> autoload plays
/// on the <c>Music</c> bus and through a pause. The start menu, the city map and the drive each cue their theme on the
/// <c>background</c> channel, and the city map carries <c>scenes/location_music.tscn</c> with the four looping location
/// tracks. A music node of the verification's own fades a clip in on a channel, crossfades to the next, lets the same
/// clip play on, plays channels over each other, stops one, and keeps fading while the game is paused, but pauses a
/// clip that pauses with the game. The location music asks for its tracks on the <c>location</c> channel: the same id
/// plays on, an unknown id, <c>#bgm_stop</c>, the map, the story's end, its failure and a change of scene stop it, and a
/// track registered as <c>stop</c> is warned about and never plays. Last, it plays
/// <c>location_music_story.ink.json</c> through the main scene: the themes follow the scenes and the location tracks
/// follow the story, over a drive and a conversation, and no location music is left while the bike is driven or in
/// the start menu.
/// </summary>
public partial class MusicVerificationNode : Node
{
    private const string StartMenu = "res://scenes/start_menu.tscn";
    private const string CityMap = "res://scenes/city_map.tscn";
    private const string Driving = "res://scenes/driving/driving.tscn";
    private const string StoryFile = "res://tests/godot/location_music_story.ink.json";
    private const string Background = MusicChannels.Background;
    private const string Location = MusicChannels.Location;
    private const float Fade = 0.3f;

    private static readonly string[] Ids = ["garage", "high_garden", "kinashi_tower", "bravo_labs"];

    private readonly List<IDomainEvent> _events = [];
    private int _turn;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            CheckAutoload();
            CheckCue(StartMenu, "Music", "menu", "res://content/music/", pausesWithGame: false);
            CheckCue(CityMap, "Music", "map", "res://content/music/", pausesWithGame: false);
            CheckCue(Driving, "DrivingMusic", "driving", "res://content/music/driving/", pausesWithGame: true);
            CheckCityMapLocationMusic();
            await CheckChannels();
            await CheckLocationMusic();
            await CheckStopTrack();
            await CheckThroughTheGame();
            GD.Print("MUSIC VERIFICATION PASSED: the Music autoload on the Music bus; the start menu's, the city map's and the drive's themes cued on the background channel; channels that fade in, crossfade, play the same clip on, play over each other, stop, fade while paused and pause a clip with the game; the location tracks asked for on the location channel, stopped by an unknown id, #bgm_stop, the map, the story's end and failure and a change of scene, and a track called 'stop' left out; and through the game, the themes following the scenes and the tracks following the story over a drive and a conversation, with no location music left while driving or in the start menu.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GD.PrintErr("Events: " + string.Join(", ", _events.Select(e => e.ToString())));
            VerificationExit.Quit(this, 1);
        }
    }

    private MusicNode Autoload() =>
        GetTree().Root.GetNodeOrNull<MusicNode>("Music") ?? throw new Exception("There is no Music autoload (a MusicNode at /root/Music).");

    private void CheckAutoload()
    {
        var music = Autoload();
        Check(music.ProcessMode == ProcessModeEnum.Always, $"The Music autoload has process mode {music.ProcessMode}, not Always.");
        Check(music.Bus == "Music", $"The Music autoload plays on '{music.Bus}', not 'Music'.");
        Check(AudioServer.GetBusIndex(music.Bus) >= 0, "The bus layout has no 'Music' bus.");
        Check(music.FadeInSeconds > 0f && music.FadeOutSeconds > 0f, "The Music autoload does not fade.");
    }

    private static void CheckCue(string scene, string path, string id, string folder, bool pausesWithGame)
    {
        var root = VerificationScene.Load(scene).Instantiate();
        try
        {
            Check(!Descendants(root).OfType<AudioStreamPlayer>().Any(player => player.Bus == "Music"),
                $"{scene} still has a music player of its own: {string.Join(", ", Descendants(root).OfType<AudioStreamPlayer>().Where(p => p.Bus == "Music").Select(p => p.Name))}.");
            var cue = root.GetNodeOrNull<MusicCueNode>(path);
            Check(cue is not null, $"{scene} has no MusicCueNode at '{path}'.");
            Check(cue!.Channel == Background, $"{scene}'s music cue plays on '{cue.Channel}', not '{Background}'.");
            Check(cue.Id == id, $"{scene}'s music cue is '{cue.Id}', not '{id}'.");
            Check(cue.CueOnSetup, $"{scene}'s music cue does not cue by itself.");
            Check(cue.PausesWithGame == pausesWithGame, $"{scene}'s music cue {(cue.PausesWithGame ? "pauses" : "does not pause")} with the game.");
            Check(cue.Stream is AudioStreamOggVorbis { Loop: true } && cue.Stream.ResourcePath.StartsWith(folder),
                $"{scene}'s music cue plays {cue.Stream?.ResourcePath ?? "nothing"}, not a looping Ogg Vorbis stream in {folder}.");
        }
        finally
        {
            root.Free();
        }
    }

    private static void CheckCityMapLocationMusic()
    {
        var map = VerificationScene.Load(CityMap).Instantiate();
        try
        {
            var music = map.GetNodeOrNull<LocationMusicNode>("LocationMusic");
            Check(music is not null, "The city map has no LocationMusicNode named LocationMusic.");
            var ids = music!.Tracks.Select(track => track.Id).ToArray();
            Check(ids.SequenceEqual(Ids), $"The city map's LocationMusic has the tracks [{string.Join(", ", ids)}].");
            foreach (var track in music.Tracks)
            {
                Check(track.ResourcePath == $"res://content/music/location/{track.Id}.tres", $"The track '{track.Id}' is {track.ResourcePath}.");
                Check(track.Stream is AudioStreamOggVorbis { Loop: true }, $"The track '{track.Id}' is not a looping Ogg Vorbis stream.");
                Check(track.Stream!.ResourcePath.StartsWith("res://content/music/location/"), $"The track '{track.Id}' plays {track.Stream.ResourcePath}.");
            }
            Check(music._GetConfigurationWarnings().Length == 0, "The city map's LocationMusic has warnings: " + string.Join("; ", music._GetConfigurationWarnings()));
        }
        finally
        {
            map.Free();
        }
    }

    /// <summary>A music node of the verification's own, with short fades, whose changes are recorded.</summary>
    private MusicNode Player(string name)
    {
        var music = new MusicNode { Name = name, FadeInSeconds = Fade, FadeOutSeconds = Fade, ProcessMode = ProcessModeEnum.Always };
        music.EmitDomainEvent += dto => _events.Add(dto.Value);
        AddChild(music);
        return music;
    }

    /// <summary>A second of silence that loops, as a clip of the verification's own.</summary>
    private static AudioStreamWav Clip() => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = 22050,
        Stereo = false,
        Data = new byte[22050 * 2],
        LoopMode = AudioStreamWav.LoopModeEnum.Forward,
        LoopEnd = 22050,
    };

    private static AudioStreamPlayer[] Players(Node music) =>
        music.GetChildren().OfType<AudioStreamPlayer>().Where(player => !player.IsQueuedForDeletion()).ToArray();

    private static AudioStreamPlayer[] Players(Node music, string channel) =>
        Players(music).Where(player => player.Name.ToString().StartsWith(channel + "_")).ToArray();

    private static string Describe(Node music) =>
        "[" + string.Join(", ", Players(music).Select(p => $"{p.Name} {p.VolumeLinear:0.00}{(p.Playing ? "" : " stopped")}")) + "]";

    private static void Send(Node node, IDomainEvent value) =>
        ((IDomainEventConsumer)node).OnDomainEvent(new DomainEventDto { Value = value });

    /// <summary>After the fades are over: only <paramref name="clip"/> plays on <paramref name="channel"/>, at full volume, or nothing.</summary>
    private static void Settled(Node music, string channel, string? clip, string when)
    {
        var players = Players(music, channel);
        if (clip is null)
        {
            Check(players.Length == 0, $"{when}: '{channel}' still plays: {Describe(music)}.");
            return;
        }
        Check(players.Length == 1, $"{when}: {players.Length} clips play on '{channel}', not only '{clip}': {Describe(music)}.");
        var player = players[0];
        // A clip that comes back while its old player still fades out gets a numbered name: map, then map2.
        Check(System.Text.RegularExpressions.Regex.IsMatch(player.Name, $"^{channel}_{clip}\\d*$"), $"{when}: '{player.Name}' plays on '{channel}', not '{clip}'.");
        Check(player.Playing, $"{when}: '{clip}' is not playing.");
        Check(player.Bus == "Music", $"{when}: '{clip}' plays on '{player.Bus}'.");
        Check(player.VolumeLinear > 0.99f, $"{when}: '{clip}' plays at {player.VolumeLinear}, not at full volume.");
    }

    private async Task CheckChannels()
    {
        var music = Player("Channels");
        var menu = Clip();
        var map = Clip();
        var garage = Clip();
        try
        {
            Send(music, new MusicPlayRequestedEvent(Background, "menu", menu));
            var first = Players(music).Single();
            Check(first.VolumeLinear < 0.05f, $"The menu starts at {first.VolumeLinear}, not faded down.");
            await Seconds(Fade + 0.2);
            Settled(music, Background, "menu", "after the menu");
            Check(Last<MusicChangedEvent>() == new MusicChangedEvent(Background, "menu", null), $"The menu published {Last<MusicChangedEvent>()}.");

            var changes = _events.OfType<MusicChangedEvent>().Count();
            Send(music, new MusicPlayRequestedEvent(Background, "menu", menu));
            await Seconds(Fade + 0.2);
            Settled(music, Background, "menu", "after the menu again");
            Check(ReferenceEquals(Players(music).Single(), first), "The menu started over when asked for again.");
            Check(_events.OfType<MusicChangedEvent>().Count() == changes, "Asking for the menu again published a change.");

            // Another channel plays over the first.
            Send(music, new MusicPlayRequestedEvent(Location, "garage", garage));
            await Seconds(Fade + 0.2);
            Settled(music, Background, "menu", "with the garage over it");
            Settled(music, Location, "garage", "over the menu");

            // A crossfade on one channel leaves the other alone.
            Send(music, new MusicPlayRequestedEvent(Background, "map", map));
            await Seconds(Fade / 2);
            var both = Players(music, Background);
            Check(both.Length == 2, $"Halfway through the crossfade, {Describe(music)} play.");
            Check(both.All(p => p.VolumeLinear is > 0.05f and < 0.95f), $"Halfway through the crossfade, the volumes are {Describe(music)}.");
            await Seconds(Fade + 0.2);
            Settled(music, Background, "map", "after the crossfade");
            Settled(music, Location, "garage", "after the crossfade under it");
            Check(!IsInstanceValid(first) || first.IsQueuedForDeletion(), "The menu's player was not freed once it had faded out.");
            Check(Last<MusicChangedEvent>() == new MusicChangedEvent(Background, "map", "menu"), $"The crossfade published {Last<MusicChangedEvent>()}.");

            Send(music, new MusicStopRequestedEvent(Location));
            await Seconds(Fade + 0.2);
            Settled(music, Location, null, "after the location stopped");
            Settled(music, Background, "map", "after the location stopped");
            Check(Last<MusicChangedEvent>() == new MusicChangedEvent(Location, null, "garage"), $"The stop published {Last<MusicChangedEvent>()}.");
            changes = _events.OfType<MusicChangedEvent>().Count();
            Send(music, new MusicStopRequestedEvent(Location));
            Send(music, new MusicStopRequestedEvent("nowhere"));
            Check(_events.OfType<MusicChangedEvent>().Count() == changes, "Stopping a silent channel published a change.");

            // Changes in quick succession: whatever was fading in fades out from where it got to.
            Send(music, new MusicPlayRequestedEvent(Background, "menu", menu));
            await Frames(3);
            Send(music, new MusicPlayRequestedEvent(Background, "garage", garage));
            await Frames(3);
            Send(music, new MusicPlayRequestedEvent(Background, "map", map));
            await Seconds(Fade + 0.2);
            Settled(music, Background, "map", "after three clips in a row");

            // The pause menu pauses the game, not the music: it fades and plays on. A drive's music pauses with it.
            GetTree().Paused = true;
            try
            {
                Send(music, new MusicPlayRequestedEvent(Background, "menu", menu));
                Send(music, new MusicPlayRequestedEvent(Location, "driving", garage, PausesWithGame: true));
                await Seconds(Fade + 0.2);
                Settled(music, Background, "menu", "while the game is paused");
                Check(!Players(music, Background).Single().StreamPaused, "The menu is paused with the game.");
                var driving = Players(music, Location).Single();
                Check(driving.ProcessMode == ProcessModeEnum.Pausable, $"A clip that pauses with the game has process mode {driving.ProcessMode}.");
                Check(!driving.CanProcess(), "A clip that pauses with the game still processes while it is paused.");
            }
            finally
            {
                GetTree().Paused = false;
            }
            await Frames(2);
            Check(Players(music, Location).Single().CanProcess(), "A clip that pauses with the game does not go on once the game does.");
        }
        finally
        {
            music.QueueFree();
            await Frames(1);
        }
    }

    /// <summary>The location music node of <c>scenes/location_music.tscn</c>, its requests handed to a music node of the verification's own.</summary>
    private (LocationMusicNode Location, MusicNode Music) LocationMusic(LocationMusicNode? node = null)
    {
        var music = Player("LocationPlayer");
        var location = node ?? VerificationScene.Load("res://scenes/location_music.tscn").Instantiate<LocationMusicNode>();
        location.EmitDomainEvent += dto =>
        {
            _events.Add(dto.Value);
            music.OnDomainEvent(dto);
        };
        AddChild(location);
        return (location, music);
    }

    private void Line(LocationMusicNode music, params string[] tags) =>
        music.OnDomainEvent(new DomainEventDto
        {
            Value = new StoryLineEvent("location-music", ++_turn, "A line.", tags.ToImmutableList(), true),
        });

    private async Task CheckLocationMusic()
    {
        var (location, music) = LocationMusic();
        try
        {
            Line(location);
            Line(location, "bark: hello");
            await Frames(2);
            Settled(music, Location, null, "an untagged line");
            Check(!_events.OfType<MusicPlayRequestedEvent>().Any(e => e.Channel == Location), "An untagged line asked for location music.");

            Line(location, "bark: hello", "bgm_garage");
            Check(Last<MusicPlayRequestedEvent>() is { Channel: Location, Clip: "garage" } request &&
                  request.Stream.ResourcePath.StartsWith("res://content/music/location/"),
                $"#bgm_garage asked for {Last<MusicPlayRequestedEvent>()}.");
            await Seconds(Fade + 0.2);
            Settled(music, Location, "garage", "after #bgm_garage");
            var garage = Players(music, Location).Single();

            Line(location, "BGM_Garage");
            Check(Last<MusicPlayRequestedEvent>() is { Clip: "garage" }, "#BGM_Garage did not ask for the garage by its registered id.");
            await Seconds(Fade + 0.2);
            Check(ReferenceEquals(Players(music, Location).Single(), garage), "The garage started over when asked for again.");

            Line(location, "bgm_high_garden");
            await Seconds(Fade + 0.2);
            Settled(music, Location, "high_garden", "after the crossfade");
            Check(Last<MusicChangedEvent>() == new MusicChangedEvent(Location, "high_garden", "garage"), $"The crossfade published {Last<MusicChangedEvent>()}.");

            // An id no track has: the track playing still fades out.
            Line(location, "bgm_yamamoto");
            var asked = _events.Last(e => e is MusicPlayRequestedEvent or MusicStopRequestedEvent);
            Check(asked is MusicStopRequestedEvent { Channel: Location }, $"An unknown id asked for {asked}.");
            await Seconds(Fade + 0.2);
            Settled(music, Location, null, "after an unknown id");

            Line(location, "bgm_kinashi_tower");
            await Seconds(Fade + 0.2);
            Line(location, "bgm_stop");
            await Seconds(Fade + 0.2);
            Settled(music, Location, null, "after #bgm_stop");
            Check(Last<MusicChangedEvent>() == new MusicChangedEvent(Location, null, "kinashi_tower"), $"#bgm_stop published {Last<MusicChangedEvent>()}.");

            // The map, the story's end, its failure and a change of scene stop it too.
            IDomainEvent[] stops =
            [
                new MapOptionsOfferedEvent("location-music", ++_turn, ImmutableList<MapOption>.Empty),
                new StoryEndedEvent("location-music", ++_turn),
                new StoryFailedEvent("location-music", ++_turn, "verification"),
                new SceneChangeRequestedEvent(StartMenu),
            ];
            foreach (var stop in stops)
            {
                Line(location, "bgm_bravo_labs");
                await Seconds(Fade + 0.2);
                Settled(music, Location, "bravo_labs", $"before {stop.GetType().Name}");
                Send(location, stop);
                await Seconds(Fade + 0.2);
                Settled(music, Location, null, $"after {stop.GetType().Name}");
            }
        }
        finally
        {
            location.QueueFree();
            music.QueueFree();
            await Frames(1);
        }
    }

    private async Task CheckStopTrack()
    {
        var node = new LocationMusicNode { Name = "StopTrack" };
        var garage = GD.Load<LocationTrackResource>("res://content/music/location/garage.tres");
        node.Tracks = new Godot.Collections.Array<LocationTrackResource>
        {
            garage,
            new() { Id = "Stop", Stream = garage.Stream },
        };
        var warnings = node._GetConfigurationWarnings();
        Check(warnings.Length == 1 && warnings[0].Contains("'Stop'") && warnings[0].Contains("bgm_stop"),
            $"A track called 'Stop' gives the warnings [{string.Join("; ", warnings)}].");
        var (location, music) = LocationMusic(node);
        try
        {
            Line(location, "bgm_garage");
            await Seconds(Fade + 0.2);
            Settled(music, Location, "garage", "with a track called 'stop'");
            Line(location, "bgm_stop");
            await Seconds(Fade + 0.2);
            Settled(music, Location, null, "#bgm_stop, with a track called 'stop'");
        }
        finally
        {
            location.QueueFree();
            music.QueueFree();
            await Frames(1);
        }
    }

    /// <summary>
    /// The story on the real city map, through the main scene and the Music autoload: the start menu's, the map's and
    /// the drive's themes follow the scenes, the location tracks follow the story, the map and the drive have none, and
    /// a new city map after the drive starts the destination's track.
    /// </summary>
    private async Task CheckThroughTheGame()
    {
        _events.Clear();
        var autoload = Autoload();
        var main = VerificationScene.Load("res://scenes/main.tscn").Instantiate();
        var bus = main.GetNode<EventBusNode>("EventBus");
        bus.DomainEvent += dto => _events.Add(dto.Value);
        var whileDriving = new List<string>();
        bus.DomainEvent += dto =>
        {
            if (dto.Value is SceneChangedEvent changed && changed.ScenePath.Contains("/driving/"))
                whileDriving.Add($"{changed.ScenePath}: {LeftOver(autoload)}");
        };
        AddChild(main);
        try
        {
            await Until(() => _events.OfType<SceneChangedEvent>().Any(e => e.ScenePath.EndsWith("start_menu.tscn")), "the start menu");
            await Until(() => autoload.PlayingOn(Background) == "menu", "the start menu's theme");
            Publish(bus, new StoryImportRequestedEvent("location-music", StoryFile));
            await Until(() => _events.OfType<StoryImportedEvent>().Any(e => e.RequestId == "location-music"), "the import");
            Publish(bus, new SceneChangeRequestedEvent(CityMap));

            await Until(() => _events.OfType<MusicChangedEvent>().Any(e => e is { Channel: Location, Clip: "garage" }), "the garage's track", 30);
            Check(autoload.PlayingOn(Background) == "map", $"On the city map, the background plays '{autoload.PlayingOn(Background)}', not the map's theme.");
            // The scene is one line long, so the dialog may hand over to the map, and the track fade out again, before
            // it is at full volume: it is enough that it plays, on the music bus.
            var started = Players(autoload, Location);
            Check(started.Length == 1 && started[0].Name == "location_garage" && started[0].Playing && started[0].Bus == "Music",
                $"On the city map, the garage does not play on the music bus: {Describe(autoload)}.");

            var picked = new HashSet<int>();
            var deadline = Time.GetTicksMsec() + 120_000;
            while (!_events.OfType<StoryEndedEvent>().Any())
            {
                Check(Time.GetTicksMsec() < deadline, "The story timed out.");
                if (_events.OfType<StoryFailedEvent>().LastOrDefault() is { } failure)
                    throw new Exception("The story failed: " + failure);
                if (_events.OfType<MapOptionsOfferedEvent>().LastOrDefault() is { Options.Count: > 0 } offered && picked.Add(offered.Turn))
                {
                    await Seconds(2.5);
                    Check(LeftOver(autoload) == "none", "Location music still plays on the map: " + Describe(autoload));
                    Publish(bus, new MapOptionChosenEvent(offered.StoryId, offered.Turn, offered.Options[0].Index));
                }
                await PressTab();
                await Frames(8);
            }

            var tracks = _events.OfType<MusicChangedEvent>().Where(e => e.Channel == Location).Select(e => e.Clip ?? "-").ToArray();
            Check(tracks.SequenceEqual(["garage", "-", "kinashi_tower", "-", "high_garden", "-"]),
                $"The location music went [{string.Join(", ", tracks)}].");
            var themes = _events.OfType<MusicChangedEvent>().Where(e => e.Channel == Background).Select(e => e.Clip ?? "-").ToArray();
            Check(themes.Contains("driving") && themes.SequenceEqual(themes.Where((theme, index) => index == 0 || theme != themes[index - 1])),
                $"The background music went [{string.Join(", ", themes)}], without the drive's theme, or with a theme asked for twice in a row.");
            Check(themes.SkipWhile(theme => theme != "driving").Skip(1).FirstOrDefault() == "map",
                $"The map's theme did not follow the drive's: [{string.Join(", ", themes)}].");
            Check(whileDriving.Count > 0, "The story never left the city map for the drive.");
            Check(whileDriving.All(entry => entry.EndsWith(": none")),
                "Location music was left in the drive: " + string.Join("; ", whileDriving));

            // Back to the start menu while a track plays: the location music stops, and the menu's theme comes back.
            var before = _events.Count;
            Publish(bus, new SceneChangeRequestedEvent(CityMap));
            await Until(() => _events.Skip(before).OfType<MusicChangedEvent>().Any(e => e is { Channel: Location, Clip: "garage" }), "the garage's track again", 30);
            before = _events.Count;
            Publish(bus, new SceneChangeRequestedEvent(StartMenu));
            await Until(() => _events.Skip(before).OfType<SceneChangedEvent>().Any(e => e.ScenePath.EndsWith("start_menu.tscn")), "the start menu again");
            await Until(() => autoload.PlayingOn(Background) == "menu", "the start menu's theme again");
            Check(autoload.PlayingOn(Location) is null, $"Location music was left in the start menu: '{autoload.PlayingOn(Location)}'.");
            await Seconds(autoload.FadeOutSeconds + 0.3);
            Check(LeftOver(autoload) == "none", "A location track's player outlived the city map: " + Describe(autoload));
        }
        finally
        {
            main.QueueFree();
            await Frames(2);
        }
    }

    /// <summary>The location music still playing in the autoload; "none" for none.</summary>
    private static string LeftOver(MusicNode music)
    {
        var tracks = Players(music, Location).Count(p => p.Playing);
        return tracks == 0 ? "none" : $"{tracks} location tracks playing";
    }

    private T? Last<T>() where T : class, IDomainEvent => _events.OfType<T>().LastOrDefault();

    private static void Publish(EventBusNode bus, IDomainEvent value) =>
        bus.OnDomainEvent(new DomainEventDto { Value = value });

    private async Task PressTab()
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab, Pressed = true });
        await Frames(2);
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab, Pressed = false });
    }

    private async Task Until(Func<bool> done, string what, double seconds = 10)
    {
        var deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (!done())
        {
            if (Time.GetTicksMsec() > deadline)
                throw new Exception($"Timed out waiting for {what}.");
            await Frames(1);
        }
    }

    private async Task Seconds(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, processAlways: true), SceneTreeTimer.SignalName.Timeout);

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
