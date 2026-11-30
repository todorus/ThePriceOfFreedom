using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using InteractiveFiction.Domain.Tests.support;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>
/// <c>content/stories/mission_test/</c>: a story to try missions and their time limits with in the game. Each choice of
/// its hub puts missions on the map; these tests check the map offers what each test says, and that the story tells
/// the outcome it is handed.
/// </summary>
public sealed class MissionTestStoryTests
{
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "stories", "mission_test");
    private static readonly string SourcePath = Path.Combine(Directory, "story.ink");
    private static readonly string JsonPath = Path.Combine(Directory, "story.ink.json");

    private static readonly DayConfiguration Days = Day("morning");

    private static readonly GameWorld City = WorldOf(
            Days,
            Places("garage", "high_garden", "bravo_labs", "kinashi_tower", "power_substation", "yamamoto"),
            Resident("courier", "garage"))
        .WithPlayer("courier");

    private static readonly string[] Hub =
    [
        "Plenty of time: 2 minutes", "Tight: 45 seconds", "Hopeless: 10 seconds", "No time limit",
        "Several limits on one map", "Mistakes (they are logged as errors)", "The End",
    ];

    private static MapChoiceOption Mission(int index, string destination, string description, double? seconds) =>
        MapChoiceOption.Of(index, WorldBuilder.Mission("garage", destination, description) with
        {
            TimeLimit = seconds is { } s ? TimeSpan.FromSeconds(s) : null,
        });

    [Fact]
    public void Json_IsTheCompiledSource()
    {
        Assert.Equal(Json(File.ReadAllText(SourcePath), Directory), File.ReadAllText(JsonPath));
    }

    [Fact]
    public void Json_ImportsAsAStory()
    {
        Assert.IsType<StoryImportSucceeded>(StoryImporter.Import("import:story.ink.json", File.ReadAllText(JsonPath)));
    }

    [Fact]
    public void Story_NeedsOnlyTheCharacterAndLocationIntegrations()
    {
        Assert.Empty(Load().MissingBindings);
    }

    [Fact]
    public void Story_OpensWithTheHub_AsButtons()
    {
        var (runtime, world) = Start();

        var offer = DialogChoices.Sort(runtime.Choices, world);

        Assert.False(offer.IsMap);
        Assert.Equal(Hub, offer.Texts.Select(option => option.Text));
        Assert.Equal(At("garage"), world.LocationNow(Who("courier")));
    }

    public static TheoryData<int, MapChoiceOption[]> Maps() => new()
    {
        { 0, [Mission(0, "high_garden", "Plenty of time", 120)] },
        { 1, [Mission(0, "kinashi_tower", "Tight", 45)] },
        { 2, [Mission(0, "bravo_labs", "Hopeless", 10)] },
        { 3, [Mission(0, "power_substation", "No time limit", null)] },
        {
            4,
            [
                Mission(0, "power_substation", "Five minutes", 300),
                Mission(1, "yamamoto", "Forty-two and a half seconds", 42.5),
                Mission(2, "high_garden", "One minute", 60),
                MapChoiceOption.Of(3, Conversation("bravo_labs", "Talk at Bravo Labs")),
            ]
        },
        { 5, [Mission(6, "power_substation", "The one that works", 180)] },
    };

    [Theory]
    [MemberData(nameof(Maps))]
    public void EveryTest_PutsTheMissionsItSaysOnTheMap(int test, MapChoiceOption[] expected)
    {
        var offer = OpenMap(test).Offer;

        Assert.True(offer.IsMap);
        Assert.Equal(expected, offer.MapOptions);
    }

    [Fact]
    public void OnlyTheMistakes_AreRejected_EachWithItsReason()
    {
        for (var test = 0; test < 5; test++)
            Assert.Empty(OpenMap(test).Offer.Rejections);

        var rejections = OpenMap(5).Offer.Rejections;

        Assert.Equal(6, rejections.Count);
        Assert.Contains("\"tme\"", rejections[0]);
        Assert.Contains("\"0\"", rejections[1]);
        Assert.Contains("\"soon\"", rejections[2]);
        Assert.Contains("more than once", rejections[3]);
        Assert.Contains("no description", rejections[4]);
        Assert.Contains("starts where it ends", rejections[5]);
    }

    [Theory]
    [InlineData(0, true, "You made it, within 2:00.000: mission_deadline_met is true.")]
    [InlineData(0, false, "Too late: the 2:00.000 ran out before you arrived. mission_deadline_met is false.")]
    [InlineData(1, true, "You made it, within 0:45.000: mission_deadline_met is true.")]
    [InlineData(2, false, "Too late: the 0:10.000 ran out before you arrived. mission_deadline_met is false.")]
    [InlineData(3, true, "You arrived. There was no time limit, so you made the deadline: mission_deadline_met is true.")]
    [InlineData(5, false, "Too late: the 3:00.000 ran out before you arrived. mission_deadline_met is false.")]
    public void AfterTheDrive_TheStoryTellsTheOutcomeItWasHanded(int test, bool deadlineMet, string line)
    {
        var (runtime, world, offer) = OpenMap(test);

        var (resumed, reads) = Drive(runtime, world, offer.MapOptions[0].Index, deadlineMet);

        Assert.Equal(line, reads.Text().Split('\n')[0]);
        Assert.Equal(Hub, resumed.Choices.Select(choice => choice.Text));
    }

    [Fact]
    public void AMission_LeavesMovingTheCourier_ToTheGame()
    {
        var (runtime, world, offer) = OpenMap(4);

        var (_, reads) = Drive(runtime, world, offer.MapOptions[1].Index, deadlineMet: true);

        Assert.Equal(At("garage"), reads[^1].Transaction.World.LocationNow(Who("courier")));
        Assert.StartsWith("You made it, within 0:42.500", reads.Text());
        Assert.DoesNotContain("move_character(\"courier\"", File.ReadAllText(SourcePath));
    }

    [Fact]
    public void AConversation_TellsNothingNew_AboutTheDeadline()
    {
        var (runtime, world, offer) = OpenMap(4);
        runtime.Choose(offer.MapOptions[3].Index);

        var reads = runtime.ReadAll(world);

        Assert.StartsWith("A conversation, not a mission", reads.Text());
        Assert.Contains("(false)", reads.Text());
    }

    [Fact]
    public void TheHub_CountsTheRides_OnTimeAndLate()
    {
        var (runtime, world, offer) = OpenMap(0);
        var (resumed, reads) = Drive(runtime, world, offer.MapOptions[0].Index, deadlineMet: true);
        world = reads[^1].Transaction.World;
        resumed.Choose(2);
        world = resumed.ReadAll(world)[^1].Transaction.World;
        var map = DialogChoices.Sort(resumed.Choices, world);
        (resumed, reads) = Drive(resumed, world, map.MapOptions[0].Index, deadlineMet: false);
        world = reads[^1].Transaction.World;

        Assert.Contains("Rides so far: 2, 1 on time and 1 late.", reads.Text());
        resumed.Choose(Hub.Length - 1);
        Assert.Equal("That is every test: 2 rides, 1 on time and 1 late.", resumed.ReadAll(world).Text());
        Assert.True(resumed.HasEnded);
    }

    [Fact]
    public void Story_PlaysWithoutTheGame_AsInkyPlaysIt()
    {
        // Inky plays with inklecate: nothing bound, so the fallbacks in functions.ink run, and mission_deadline_met
        // keeps the value variables.ink declares it with.
        var story = new Ink.Runtime.Story(File.ReadAllText(JsonPath)) { allowExternalFunctionFallbacks = true };
        var lines = new List<string>();
        foreach (var pick in new[] { 0, 0, 6 })
        {
            while (story.canContinue)
                lines.Add(story.Continue().TrimEnd());
            story.ChooseChoiceIndex(pick);
        }
        while (story.canContinue)
            lines.Add(story.Continue().TrimEnd());

        Assert.False(story.hasError);
        Assert.Contains("Too late: the 2:00.000 ran out before you arrived. mission_deadline_met is false.", lines);
        Assert.Equal("That is every test: 1 rides, 0 on time and 1 late.", lines[^1]);
    }

    private static StoryRuntime Load()
    {
        var runtime = new StoryRuntime("mission_test", File.ReadAllText(JsonPath));
        new CharacterStoryIntegration(Days).Register(runtime);
        new LocationStoryIntegration().Register(runtime);
        return runtime;
    }

    /// <summary>The story at its hub, and the world as its opening left it.</summary>
    private static (StoryRuntime Runtime, GameWorld World) Start()
    {
        var runtime = Load();
        var reads = runtime.ReadAll(City);
        return (runtime, reads[^1].Transaction.World);
    }

    /// <summary>Picks test <paramref name="test"/> at the hub, and reads the choices as the dialog offers them.</summary>
    private static (StoryRuntime Runtime, GameWorld World, ChoiceOffer Offer) OpenMap(int test)
    {
        var (runtime, world) = Start();
        runtime.Choose(test);
        world = runtime.ReadAll(world)[^1].Transaction.World;
        return (runtime, world, DialogChoices.Sort(runtime.Choices, world));
    }

    /// <summary>
    /// Drives the mission of choice <paramref name="index"/> as the game does: the story is suspended with the choice
    /// made, then resumed in a new runtime with the outcome set, and reads on to the hub.
    /// </summary>
    private static (StoryRuntime Resumed, IReadOnlyList<StoryRead> Reads) Drive(
        StoryRuntime runtime, GameWorld world, int index, bool deadlineMet)
    {
        runtime.Choose(index);
        var state = runtime.SaveState();

        var resumed = Load();
        resumed.RestoreState(state);
        foreach (var (name, value) in MissionOutcome.Variables(deadlineMet))
            resumed.SetVariable(name, value);
        return (resumed, resumed.ReadAll(world));
    }
}
