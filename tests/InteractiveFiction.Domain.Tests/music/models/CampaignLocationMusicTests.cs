using System.Text.RegularExpressions;
using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Music.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.music.models;

/// <summary>
/// The campaign's <c>#bgm_</c> tags against the registered location tracks: every id is one, and played through the
/// real integrations, every scene the courier arrives at plays its location's track, or none where there is none.
/// </summary>
public sealed class CampaignLocationMusicTests
{
    private static readonly string Stories = Path.Combine(AppContext.BaseDirectory, "stories", "story");
    private static readonly string Tracks = Path.Combine(AppContext.BaseDirectory, "music", "location");
    private static readonly string Json = File.ReadAllText(Path.Combine(Stories, "story.json"));
    private static readonly string[] Roles = ["courier", "mechanic", "heiress", "father", "treasurer", "shepard", "reporter"];

    /// <summary>The ids of the tracks in <c>content/music/location/</c>, as their resources give them.</summary>
    private static string[] RegisteredIds() =>
        Directory.GetFiles(Tracks, "*.tres")
            .Select(file => Regex.Match(File.ReadAllText(file), "^Id = \"(?<id>[^\"]*)\"", RegexOptions.Multiline))
            .Where(match => match.Success)
            .Select(match => match.Groups["id"].Value)
            .ToArray();

    [Fact]
    public void TheTracks_AreTheFourLocations_ByTheirIds()
    {
        Assert.Equal(["bravo_labs", "garage", "high_garden", "kinashi_tower"], RegisteredIds().Order());
        Assert.All(Directory.GetFiles(Tracks, "*.tres"), file =>
            Assert.Contains($"Id = \"{Path.GetFileNameWithoutExtension(file)}\"", File.ReadAllText(file)));
    }

    [Fact]
    public void NoTrack_IsCalledStop()
    {
        Assert.DoesNotContain(RegisteredIds(), LocationMusicTags.IsStop);
    }

    [Fact]
    public void EveryBgmTag_InTheCampaign_IsStopOrARegisteredTrack()
    {
        var registered = RegisteredIds();
        var tags = Directory.GetFiles(Stories, "*.ink", SearchOption.AllDirectories)
            .SelectMany(file => File.ReadAllLines(file)
                .Where(line => !line.TrimStart().StartsWith("//"))
                .SelectMany(line => Regex.Matches(line, @"#\s*(bgm_[^\s#]*)", RegexOptions.IgnoreCase))
                .Select(match => (File: Path.GetRelativePath(Stories, file), Tag: match.Groups[1].Value)))
            .ToList();

        Assert.NotEmpty(tags);
        Assert.All(tags, tag =>
        {
            var cue = LocationMusicTags.Read([tag.Tag]).Cue;
            Assert.True(cue is StopTrack || cue is PlayTrack play && LocationMusicTags.Find(play.Id, registered) is not null,
                $"{tag.File}: #{tag.Tag} is neither #bgm_stop nor a registered track.");
        });
    }

    [Fact]
    public void TheExport_MatchesItsSource()
    {
        Assert.Equal(Json(File.ReadAllText(Path.Combine(Stories, "story.ink")), Stories), Json);
    }

    [Fact]
    public void TheVerificationStory_MatchesItsSource_AndCuesTheTracksItSays()
    {
        var godot = Path.Combine(AppContext.BaseDirectory, "godot");
        var json = File.ReadAllText(Path.Combine(godot, "location_music_story.ink.json"));
        Assert.Equal(Json(File.ReadAllText(Path.Combine(godot, "location_music_story.ink")), godot), json);

        var runtime = new StoryRuntime("location-music", json);
        var cues = new List<LocationMusicCue?>();
        var world = new GameWorld();
        for (var turn = 0; !runtime.HasEnded && turn < 10; turn++)
        {
            foreach (var read in runtime.ReadAll(world))
                if (read.Text.Length > 0)
                    cues.Add(LocationMusicTags.Read(read.Tags).Cue);
            if (runtime.Choices.Count > 0)
                runtime.Choose(0);
        }

        Assert.Equal(
            [new PlayTrack("garage"), new PlayTrack("kinashi_tower"), new PlayTrack("high_garden"), new StopTrack(), new PlayTrack("nowhere")],
            cues);
    }

    /// <summary>The campaign, as the game plays it, with the location music the game would play with each line.</summary>
    private sealed class Play
    {
        private static readonly string[] Registered = RegisteredIds();
        private StoryRuntime _story = Load();
        private MusicChannels _music = MusicChannels.Silent;
        public GameWorld World = WorldOf(Day("morning"),
            Places("garage", "kinashi_tower", "high_garden", "bravo_labs", "yamamoto", "power_substation", "registrar"),
            Roles.Select(role => Resident(role, role is "courier" or "mechanic" ? "garage" : null)).ToArray()).WithPlayer("courier");

        /// <summary>Every line read, with the track that plays as it shows.</summary>
        public readonly List<(string Line, string? Track)> Lines = [];

        /// <summary>Every pick on the map, with where it arrives and the track of the first line after it.</summary>
        public readonly List<(string Pick, string Arrival, string? Track, bool HasLine)> Arrivals = [];

        public ChoiceOffer Offer = null!;
        public bool Ended => _story.HasEnded;

        private static StoryRuntime Load()
        {
            var runtime = new StoryRuntime("campaign", Json);
            new CharacterStoryIntegration(Day("morning")).Register(runtime);
            new StageStoryIntegration().Register(runtime);
            Assert.Empty(runtime.MissingBindings);
            return runtime;
        }

        public void ReadToMap()
        {
            for (var reads = 0; reads < 2000; reads++)
            {
                if (_story.CanContinue)
                {
                    var read = _story.Read(World, 0);
                    World = read.Transaction.World;
                    var reading = LocationMusicTags.Read(read.Tags);
                    Assert.Empty(reading.Warnings);
                    _music = reading.Cue switch
                    {
                        // As the location music node asks: the registered track, or a stop for an id with none.
                        PlayTrack play when LocationMusicTags.Find(play.Id, Registered) is { } id =>
                            _music.Play(MusicChannels.Location, id).Next,
                        PlayTrack or StopTrack => _music.Stop(MusicChannels.Location).Next,
                        _ => _music,
                    };
                    if (read.Text.Length > 0)
                        Lines.Add((read.Text, _music.On(MusicChannels.Location)));
                    continue;
                }
                if (_story.HasEnded)
                {
                    _music = _music.Stop(MusicChannels.Location).Next;
                    return;
                }
                Offer = DialogChoices.Sort(_story.Choices, World);
                if (Offer.IsMap)
                {
                    // The dialog hands over to the map: the location music fades out.
                    _music = _music.Stop(MusicChannels.Location).Next;
                    return;
                }
                _story.Choose(Assert.Single(Offer.Texts).Index);
            }
            Assert.Fail("The campaign did not reach the map or end within 2000 reads.");
        }

        public void Pick(string description)
        {
            Assert.False(Ended);
            var option = Assert.Single(Offer.MapOptions, option => option.Option.Description == description);
            World = World.Set(World.Get<Character>("courier") with { Location = option.Option.Arrival });
            _story.Choose(option.Index);
            if (option.Option.Destination is not null)
            {
                var resumed = Load();
                resumed.RestoreState(_story.SaveState());
                resumed.SetVariable(MissionOutcome.DeadlineMet, true);
                _story = resumed;
            }
            var before = Lines.Count;
            ReadToMap();
            var first = Lines.Skip(before).Cast<(string Line, string? Track)?>().FirstOrDefault(line => !StoryScreensIn(line!.Value.Line));
            Arrivals.Add((description, option.Option.Arrival.Value, first?.Track, first is not null));
        }

        private static bool StoryScreensIn(string line) => StoryScreens.Read(line) is not null;
    }

    public static TheoryData<string[]> Routes() => new()
    {
        new[]
        {
            "Meet the Heiress", "Meet the Treasurer", "Deliver the Heiress' datastick", "Report to the Heiress", "Go home",
            "Meet the Heiress", "Retrieve the Heiress's module", "Return the module to the Heiress", "Go home",
            "Meet the Heiress", "Retrieve the Heiress's capsule", "Return the capsule to the Heiress", "Go home",
            "Meet the Heiress, and John", "Retrieve the archive for the Heiress", "Drop Linda off",
            "Take the archive to the Heiress", "Go home",
        },
        new[]
        {
            "Meet the Heiress", "Meet the Treasurer", "Deliver the Treasurer's datastick", "Report to the Treasurer", "Go home",
            "Meet the Treasurer", "Retrieve the Treasurer's module", "Return the module to the Treasurer", "Go home",
            "Meet the Shepard", "Retrieve the Shepard's capsule", "Return the capsule to the Shepard", "Go home",
            "Meet the Treasurer", "Retrieve the archive for the Treasurer", "Drop Linda off",
            "Take the archive to the Treasurer", "Go home",
        },
        new[]
        {
            "Meet the Heiress", "Meet the Treasurer", "Hear the Shepard out", "Deliver the Shepard's box", "Go home",
            "Meet the Shepard", "Retrieve the Shepard's module", "Return the module to the Shepard", "Go home",
            "Meet the Treasurer", "Retrieve the Treasurer's capsule", "Return the capsule to the Treasurer", "Go home",
            "Meet the Shepard", "Retrieve the archive for the Shepard", "Drop Linda off",
            "Take the archive to the Shepard", "Go home",
        },
        new[]
        {
            "Meet the Heiress", "Meet the Treasurer", "Deliver the Heiress' datastick", "Report to the Heiress", "Go home",
            "Meet the Shepard", "Retrieve the Shepard's module", "Return the module to the Shepard", "Go home",
            "Meet the Shepard", "Meet the Heiress", "Retrieve the Shepard's capsule", "Return the capsule to the Shepard",
            "Go home",
            "Meet the Treasurer", "Meet the Shepard", "Retrieve the archive for the Shepard", "Drop Linda off",
            "Take the archive to the Shepard", "Go home",
        },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public void EveryArrival_PlaysItsLocationsTrack_OrNone(string[] route)
    {
        var play = new Play();
        play.ReadToMap();
        foreach (var pick in route)
            play.Pick(pick);
        Assert.True(play.Ended);

        var registered = RegisteredIds();
        Assert.All(play.Arrivals.Where(arrival => arrival.HasLine), arrival =>
            Assert.True(arrival.Track == (registered.Contains(arrival.Arrival) ? arrival.Arrival : null),
                $"\"{arrival.Pick}\" arrives at {arrival.Arrival}, but its first line plays {arrival.Track ?? "nothing"}."));
        // Every scene the courier arrives at has a line of its own, so it can start its track.
        Assert.All(play.Arrivals, arrival => Assert.True(arrival.HasLine, $"\"{arrival.Pick}\" arrives at a scene without a line."));
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public void TheNewsIsSilent_TheBoardroomIsAtKinashiTower_AndTheGarageIsHome(string[] route)
    {
        var play = new Play();
        play.ReadToMap();
        foreach (var pick in route)
            play.Pick(pick);

        Assert.All(play.Lines.Where(line => line.Line.StartsWith("REPORTER: \"Good morning")), line => Assert.Null(line.Track));
        Assert.All(play.Lines.Where(line => line.Line.StartsWith("In a boardroom")), line => Assert.Equal("kinashi_tower", line.Track));
        Assert.All(play.Lines.Where(line => line.Line.StartsWith("Over at") || line.Line.StartsWith("Back at the garage")),
            line => Assert.Equal("garage", line.Track));
        Assert.Equal(4, play.Lines.Count(line => line.Line.StartsWith("REPORTER: \"Good morning")));
        Assert.Equal(4, play.Lines.Count(line => line.Line.StartsWith("In a boardroom")));
        // Chapters three and four come home with "Back at the garage", and chapter four starts there "Over at the garage".
        Assert.Equal(2, play.Lines.Count(line => line.Line.StartsWith("Back at the garage")));
        Assert.Contains(play.Lines, line => line.Line == "Over at the garage..." && line.Track == "garage");
    }
}
