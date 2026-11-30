using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>Plays the canonical export through the real integrations, applying movement and mission outcomes as the game does.</summary>
public sealed class CampaignStoryTests
{
    private static readonly string Json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "stories", "story", "story.json"));
    private static readonly string[] Roles = ["courier", "mechanic", "heiress", "father", "treasurer", "shepard", "reporter"];

    private sealed class Play
    {
        private StoryRuntime _story = Load();
        public GameWorld World = WorldOf(Day("morning"),
            Places("garage", "kinashi_tower", "high_garden", "bravo_labs", "yamamoto", "power_substation", "registrar"),
            Roles.Select(role => Resident(role, role is "courier" or "mechanic" ? "garage" : null)).ToArray()).WithPlayer("courier");
        public readonly List<string> Lines = [];
        public readonly List<ChapterHeading> Chapters = [];
        public readonly List<MissionChoice> Missions = [];
        /// <summary>Where the story went on without waiting for the player: a barked line cut off, or a scene left at once.</summary>
        public readonly List<string> Interruptions = [];
        private string? _barked;
        private string? _unanswered;
        public ChoiceOffer Offer = null!;
        public bool Ended => _story.HasEnded;
        public object? Variable(string name) => _story.Variable(name);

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
                    Assert.DoesNotContain(read.Transaction.Changes, change => change is Character { Id.Value: "courier" });
                    World = read.Transaction.World;
                    if (read.Text.Length == 0) continue;
                    Lines.Add(read.Text);
                    var screen = StoryScreens.Read(read.Text);
                    Assert.False(screen is PowerShift or MalformedScreen);
                    if (_barked is not null)
                        Interruptions.Add($"The bark of \"{_barked}\" is cut off by \"{read.Text}\".");
                    else if (screen is not null && _unanswered is not null)
                        Interruptions.Add($"\"{_unanswered}\" is left at once for \"{read.Text}\".");
                    if (screen is ChapterHeading chapter) Chapters.Add(chapter);
                    _barked = StoryTags.Values(read.Tags, Barks.TagKey).IsEmpty ? null : read.Text;
                    _unanswered = screen is null ? read.Text : null;
                    continue;
                }
                if (_story.HasEnded) return;
                Offer = DialogChoices.Sort(_story.Choices, World);
                Assert.Empty(Offer.Rejections);
                if (Offer.IsMap && _unanswered is not null)
                    Interruptions.Add($"\"{_unanswered}\" is left at once for the map.");
                _barked = _unanswered = null;
                if (Offer.IsMap) return;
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
                var mission = Assert.IsType<MissionChoice>(option.Choice);
                Missions.Add(mission);
                var resumed = Load();
                resumed.RestoreState(_story.SaveState());
                resumed.SetVariable(MissionOutcome.DeadlineMet, true);
                _story = resumed;
            }
            ReadToMap();
        }

        public void ChapterOne(bool meetShepard = false)
        {
            ReadToMap();
            Pick("Meet the Heiress");
            Pick("Meet the Treasurer");
            if (meetShepard) Pick("Hear the Shepard out");
            Pick("Deliver the Heiress' datastick");
            Pick("Report to the Heiress");
            Pick("Go home");
        }
    }

    [Theory]
    [InlineData("Heiress", "Heiress", "Heiress")]
    [InlineData("Treasurer", "Shepard", "Treasurer")]
    [InlineData("Shepard", "Treasurer", "Shepard")]
    public void CompleteRoutes_PlayAllFourChapters_WithMissionResumption(string second, string third, string fourth)
    {
        var play = CompleteRoute(second, third, fourth);

        Assert.True(play.Ended);
        Assert.Equal(
            [new(1, "The Cover-Up"), new(2, "The Promise"), new(3, "The Price"), new ChapterHeading(4, "The Betrayal")],
            play.Chapters);
        Assert.Equal(At("garage"), play.World.LocationNow(Who("courier")));
        Assert.Contains(play.Missions, mission => mission.Destination == At("power_substation"));
        Assert.Contains(play.Missions, mission => mission.Destination == At("registrar"));
        Assert.Equal(third == "Heiress", play.Variable("heiress_has_module"));
        Assert.All(play.Missions, mission => Assert.True(mission.TimeLimit > TimeSpan.Zero));
        // Every other drive runs from right to left, starting with the second.
        Assert.Equal(
            Enumerable.Range(0, 9).Select(drive => drive % 2 == 0 ? TravelDirection.Right : TravelDirection.Left),
            play.Missions.Select(mission => mission.Direction));
        Assert.Null(play.Variable("heiress_power"));
        Assert.Null(play.Variable("heiress_power_at_chapter_start"));
    }

    /// <summary>
    /// The dialog reads on once a line is shown, and a new bark cuts off the one playing, so every barked line waits for
    /// a Continue before the next line or screen. A scene waits for one too before it hands over to the map or a
    /// chapter screen, so its last line is not left at once.
    /// </summary>
    [Theory]
    [InlineData("Heiress", "Heiress", "Heiress")]
    [InlineData("Treasurer", "Shepard", "Treasurer")]
    [InlineData("Shepard", "Treasurer", "Shepard")]
    public void CompleteRoutes_WaitForTheirBarks_AndBeforeEveryHandOff(string second, string third, string fourth)
    {
        var play = CompleteRoute(second, third, fourth);

        Assert.True(play.Ended);
        Assert.Empty(play.Interruptions);
    }

    private static Play CompleteRoute(string second, string third, string fourth)
    {
        var play = new Play();
        play.ChapterOne();
        play.Pick($"Meet the {second}");
        play.Pick($"Retrieve the {second}'s module");
        play.Pick($"Return the module to the {second}");
        play.Pick("Go home");
        play.Pick($"Meet the {third}");
        play.Pick($"Retrieve the {third}'s capsule");
        play.Pick($"Return the capsule to the {third}");
        play.Pick("Go home");
        play.Pick(fourth == "Heiress" ? "Meet the Heiress, and John" : $"Meet the {fourth}");
        play.Pick($"Retrieve the archive for the {fourth}");
        play.Pick("Drop Linda off");
        play.Pick($"Take the archive to the {fourth}");
        play.Pick("Go home");
        return play;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Visits_SetKnowledgeAtTheVisit_AndKeepEarlierJobsAvailable(bool metShepard)
    {
        var play = new Play();
        play.ChapterOne(metShepard);
        Assert.Equal(metShepard, play.Variable("met_shepard_1"));
        foreach (var role in new[] { "heiress", "treasurer", "shepard" })
            Assert.Equal(false, play.Variable($"met_{role}_2"));

        play.Pick("Meet the Shepard");
        Assert.Equal(true, play.Variable("met_shepard_2"));
        Assert.Equal(false, play.Variable("met_heiress_2"));
        Assert.Equal(metShepard, play.Lines.Any(line => line.Contains("You called me a charity case, don't ya remember?")));
        play.Pick("Meet the Heiress");
        Assert.Equal(true, play.Variable("met_heiress_2"));
        Assert.DoesNotContain(play.Offer.MapOptions, option => option.Option.Description == "Meet the Shepard");
        Assert.Contains(play.Offer.MapOptions, option => option.Option.Description == "Retrieve the Shepard's module");
        play.Pick("Meet the Treasurer");
        Assert.All(play.Offer.MapOptions, option => Assert.IsType<MissionChoice>(option.Choice));
        Assert.Equal(3, play.Offer.MapOptions.Count);
        play.Pick("Retrieve the Shepard's module");
        Assert.Equal(At("power_substation"), play.World.LocationNow(Who("courier")));
        Assert.Equal(true, play.Variable("met_shepard_2"));
    }
}
