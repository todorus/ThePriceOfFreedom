using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>
/// <c>syntax.ink</c>, beside every story's main file: a script of its own for writers, showing who is speaking,
/// conversations and missions with real examples, and the functions a scene calls around them. No story includes it.
/// These tests play it against the game's functions, as the city map would, and check every example does what its
/// comment says.
/// </summary>
public sealed class SyntaxReferenceTests
{
    private static readonly string Stories = Path.Combine(AppContext.BaseDirectory, "stories");
    private static readonly string Directory = Path.Combine(Stories, "story");

    private static readonly DayConfiguration Days = Day("morning");

    private static readonly CharacterId[] Speakers = [Who("courier"), Who("mechanic")];

    /// <summary>The locations it names, with the names the game gives them.</summary>
    private static readonly System.Collections.Immutable.ImmutableList<Location> Locations =
    [
        new(At("garage"), "The Garage"), new(At("high_garden"), "High Garden"), new(At("bravo_labs"), "Bravo Labs"),
        new(At("kinashi_tower"), "Kinashi Tower"), new(At("power_substation"), "Power Substation"),
        new(At("yamamoto"), "Yamamoto Memorial Hospital"),
    ];

    private static readonly GameWorld City = WorldOf(
            Days,
            Locations,
            Resident("courier", "power_substation"),
            Resident("mechanic", "yamamoto"))
        .WithPlayer("courier");

    public static TheoryData<string> EveryStory()
    {
        var data = new TheoryData<string>();
        foreach (var folder in System.IO.Directory.GetDirectories(Stories).Order(StringComparer.Ordinal))
            data.Add(Path.GetFileName(folder));
        return data;
    }

    [Theory]
    [MemberData(nameof(EveryStory))]
    public void EveryStory_HasTheSameCopy_WhichCompilesWithItsFunctionsAndVariables(string story)
    {
        var folder = Path.Combine(Stories, story);
        var source = File.ReadAllText(Path.Combine(folder, "syntax.ink"));

        Assert.Equal(File.ReadAllText(Path.Combine(Directory, "syntax.ink")), source);
        Assert.IsType<StoryImportSucceeded>(StoryImporter.Import("import:syntax", Json(source, folder)));
    }

    [Theory]
    [MemberData(nameof(EveryStory))]
    public void NoFile_IncludesIt(string story)
    {
        var files = System.IO.Directory.GetFiles(Path.Combine(Stories, story), "*.ink", SearchOption.AllDirectories);

        Assert.All(files, file => Assert.DoesNotContain("INCLUDE syntax.ink", File.ReadAllText(file)));
    }

    [Fact]
    public void ItNeeds_OnlyTheCharacterLocationAndStageFunctions()
    {
        Assert.Empty(Load().MissingBindings);
    }

    [Fact]
    public void TheSpeakingExamples_ReadAsTheySay_WithoutWarnings()
    {
        var (_, reads) = Speaking();

        var lines = reads.Select(read => DialogLines.Read(read.Text, Speakers)).ToList();

        Assert.All(lines, reading => Assert.Null(reading.Warning));
        Assert.Equal(
            [null, null, "courier", "mechanic", "courier", "mechanic", null],
            lines.Select(reading => reading.Line.Speaker?.Value));
        Assert.Equal("The Mechanic is bent over the engine when you come in.", reads[1].Text);
        // Only the quoted text is speech.
        Assert.Equal(
            ["\"Only the quoted part is speech,\"", "\"The rest is narration.\""],
            lines[3].Line.Spans.Where(span => span.IsSpeech).Select(span => span.Text.Trim()));
        Assert.True(Assert.Single(lines[5].Line.Spans).IsSpeech);
    }

    [Fact]
    public void TheSpeakingExamples_SetTheScene_AndBringTheMechanicOnAndOffTheStage()
    {
        var (world, reads) = Speaking();

        Assert.Equal(At("garage"), world.LocationNow(Who("mechanic")));
        // The story leaves the courier where the game put her.
        Assert.Equal(At("power_substation"), world.LocationNow(Who("courier")));
        Assert.Equal([new EnterStage(Who("mechanic"))], reads[1].Directions);
        Assert.Equal([new ExitStage(Who("mechanic"))], reads[6].Directions);
    }

    [Fact]
    public void TheConversationExamples_AreOfferedOnTheMap()
    {
        var (_, _, offer) = Conversations();

        Assert.True(offer.IsMap);
        Assert.Empty(offer.Rejections);
        Assert.Equal(
            [
                MapChoiceOption.Of(0, Conversation("high_garden", "Meet the Treasurer")),
                MapChoiceOption.Of(1, Conversation("bravo_labs", "Hear the Shepard out")),
            ],
            offer.MapOptions);
    }

    [Theory]
    [InlineData(0, "You are at High Garden.")]
    [InlineData(1, "You are at Bravo Labs.")]
    public void AConversation_GoesOn_WithoutTheStoryMovingTheCourier(int choice, string line)
    {
        var (runtime, world, _) = Conversations();
        runtime.Choose(choice);

        var reads = runtime.ReadAll(world);

        Assert.Equal(line, reads[0].Text);
        Assert.Equal(At("power_substation"), reads[^1].Transaction.World.LocationNow(Who("courier")));
    }

    [Fact]
    public void TheMissionExamples_AreOfferedOnTheMap_AtTheirStart_WithTheirTimeLimits()
    {
        var (_, _, offer) = Missions();

        Assert.Empty(offer.Rejections);
        Assert.Equal(
            [
                MapChoiceOption.Of(0, Mission("high_garden", "kinashi_tower", "Take the package to the tower")),
                MapChoiceOption.Of(1, Mission("high_garden", "power_substation", "Rush the medicine to the substation")
                    with { TimeLimit = TimeSpan.FromSeconds(90) }),
                MapChoiceOption.Of(2, Mission("bravo_labs", "yamamoto", "Deliver the samples")
                    with { TimeLimit = TimeSpan.FromSeconds(42.5), Direction = TravelDirection.Left }),
                MapChoiceOption.Of(3, Conversation("garage", "Go home")),
            ],
            offer.MapOptions);
    }

    [Theory]
    [InlineData(0, true, "COURIER: \"Made it to Kinashi Tower, with time to spare.\"")]
    [InlineData(1, true, "COURIER: \"Made it to Power Substation, with time to spare.\"")]
    [InlineData(2, false, "COURIER: \"Too late for Yamamoto Memorial Hospital. They're gone.\"")]
    public void AMission_ReadsMissionDeadlineMet_AsItsOutcome(int choice, bool deadlineMet, string line)
    {
        var (runtime, world, _) = Missions();

        // As the game drives a mission: the story is suspended with the choice made, then goes on with the outcome set.
        runtime.Choose(choice);
        var resumed = Load();
        resumed.RestoreState(runtime.SaveState());
        foreach (var (name, value) in MissionOutcome.Variables(deadlineMet))
            resumed.SetVariable(name, value);
        var reads = resumed.ReadAll(world);

        Assert.Equal(line, reads.Text());
        Assert.True(resumed.HasEnded);
    }

    [Fact]
    public void TheConversationAmongTheMissions_GoesBackToTheGarage_ThenToTheChapters_AndEnds()
    {
        var (runtime, world, _) = Missions();
        runtime.Choose(3);

        var reads = runtime.ReadAll(world).Where(read => read.Text.Length > 0).ToList();

        Assert.Equal("Back at The Garage, no job taken.", reads[0].Text);
        Assert.True(runtime.HasEnded);
    }

    [Fact]
    public void TheChapterExample_OpensTheNextChapter()
    {
        var (runtime, world, _) = Missions();
        runtime.Choose(3);

        var screens = runtime.ReadAll(world)
            .Where(read => read.Text.Length > 0)
            .Skip(1)
            .Select(read => InteractiveFiction.Chapters.Models.StoryScreens.Read(read.Text));

        Assert.Equal(
            [
                new InteractiveFiction.Chapters.Models.ChapterHeading(2, "The Morning After"),
            ],
            screens);
    }

    [Fact]
    public void NoExample_MovesTheCourier()
    {
        Assert.DoesNotContain(
            "move_character(\"courier\"",
            File.ReadAllText(Path.Combine(Directory, "syntax.ink")));
    }

    [Fact]
    public void ItPlaysInInky_WithTheFallbacks()
    {
        var story = new Ink.Runtime.Story(Json(File.ReadAllText(Path.Combine(Directory, "syntax.ink")), Directory))
        {
            allowExternalFunctionFallbacks = true,
        };
        var lines = new List<string>();
        for (var choices = 0; choices < 10; choices++)
        {
            while (story.canContinue)
                lines.Add(story.Continue().TrimEnd());
            if (story.currentChoices.Count == 0)
                break;
            story.ChooseChoiceIndex(0);
        }

        Assert.False(story.hasError);
        Assert.Contains("You are at high_garden.", lines);
        Assert.Contains("The mechanic is bent over the engine when you come in.", lines);
        // Inky has no drive: mission_deadline_met keeps the false variables.ink declares it with.
        Assert.Equal("COURIER: \"Too late for kinashi_tower. They're gone.\"", lines[^1]);
    }

    private static StoryRuntime Load()
    {
        var runtime = new StoryRuntime("syntax", Json(File.ReadAllText(Path.Combine(Directory, "syntax.ink")), Directory));
        new CharacterStoryIntegration(Days).Register(runtime);
        new LocationStoryIntegration().Register(runtime);
        new StageStoryIntegration().Register(runtime);
        return runtime;
    }

    /// <summary>The speaking examples' reads, up to the conversations, and the world they leave.</summary>
    private static (GameWorld World, IReadOnlyList<StoryRead> Reads) Speaking()
    {
        var reads = Load().ReadAll(City).Where(read => read.Text.Length > 0).ToList();
        return (reads[^1].Transaction.World, reads[..^1]);
    }

    /// <summary>The script at its conversations, the world there, and the choices as the dialog offers them.</summary>
    private static (StoryRuntime Runtime, GameWorld World, ChoiceOffer Offer) Conversations()
    {
        var runtime = Load();
        var world = runtime.ReadAll(City)[^1].Transaction.World;
        return (runtime, world, DialogChoices.Sort(runtime.Choices, world));
    }

    /// <summary>The script at its missions, after the first conversation, and the choices as the dialog offers them.</summary>
    private static (StoryRuntime Runtime, GameWorld World, ChoiceOffer Offer) Missions()
    {
        var (runtime, world, _) = Conversations();
        runtime.Choose(0);
        world = runtime.ReadAll(world)[^1].Transaction.World;
        return (runtime, world, DialogChoices.Sort(runtime.Choices, world));
    }
}
