using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using InteractiveFiction.Domain.Tests.support;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>
/// <c>content/stories/story/</c>, chapter one of the canonical campaign. Every decision in chapter one is made on the
/// map: whom to visit, and whose delivery to take, as a mission from where that corpo gave it. These tests play each
/// route through the export the game plays, as the dialog offers its choices, and check the pick carries through to
/// the hospital's desk and the report after it.
/// </summary>
public sealed class CoverUpStoryTests
{
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "stories", "story");
    private static readonly string SourcePath = Path.Combine(Directory, "story.ink");
    private static readonly string JsonPath = Path.Combine(Directory, "story.json");

    private static readonly GameWorld City = WorldOf(
        Day("morning"), Places("garage", "kinashi_tower", "high_garden", "bravo_labs", "yamamoto"));

    private const string Heiress = "Deliver the Heiress' datastick";
    private const string Treasurer = "Deliver the Treasurer's datastick";
    private const string Shepard = "Deliver the Shepard's box";
    private const string HearTheShepard = "Hear the Shepard out";

    private static readonly string[] ToTheTreasurer = ["Meet the Heiress", "Meet the Treasurer"];
    private static readonly string[] ToTheShepard = [.. ToTheTreasurer, HearTheShepard];

    private static MapChoiceOption Mission(int index, string start, string description, double seconds) =>
        MapChoiceOption.Of(index, WorldBuilder.Mission(start, "yamamoto", description) with
        {
            TimeLimit = TimeSpan.FromSeconds(seconds),
        });

    [Fact]
    public void Json_IsTheCompiledSource()
    {
        Assert.Equal(Json(File.ReadAllText(SourcePath), Directory), File.ReadAllText(JsonPath));
    }

    [Fact]
    public void TheTreasurersEnd_OffersBothDatasticks_EachFromWhereItWasGiven_AndTheShepard()
    {
        var play = Play(ToTheTreasurer);

        Assert.Equal(
            [
                Mission(0, "kinashi_tower", Heiress, 120),
                Mission(1, "high_garden", Treasurer, 120),
                MapChoiceOption.Of(2, Conversation("bravo_labs", HearTheShepard)),
            ],
            play.Offer.MapOptions);
    }

    [Fact]
    public void TheShepardsVisit_EndsOnHisPlea_AndAContinue_ThenTheMap()
    {
        var play = Play(ToTheShepard);

        var plea = play.Lines.FindLastIndex(line => line.Contains("Please, trust me. Do the right thing."));
        Assert.Equal(["He sets the box down on the table between them, and waits."], play.Lines[(plea + 1)..]);
        Assert.Equal(["Continue"], play.Offers[^2].Texts.Select(option => option.Text));
        Assert.Equal(
            [
                Mission(0, "kinashi_tower", Heiress, 90),
                Mission(1, "high_garden", Treasurer, 90),
                Mission(2, "bravo_labs", Shepard, 90),
            ],
            play.Offer.MapOptions);
    }

    public static TheoryData<string[], string, string, string[]> Routes() => new()
    {
        {
            [.. ToTheTreasurer, Heiress, "Report to the Heiress", "Go home"],
            "\"The Heiress.\"", "The representative nods, like she's been expecting the delivery.",
            [Heiress, Treasurer, HearTheShepard]
        },
        {
            [.. ToTheTreasurer, Treasurer, "Report to the Treasurer", "Go home"],
            "\"The Treasurer.\"", "reaches into her pouch and retrieves the man's datastick",
            [Heiress, Treasurer, HearTheShepard]
        },
        {
            [.. ToTheShepard, Heiress, "Report to the Heiress", "Go home"],
            "\"The Heiress.\"", "The representative nods, like she's been expecting the delivery.",
            [Heiress, Treasurer, Shepard]
        },
        {
            [.. ToTheShepard, Treasurer, "Report to the Treasurer", "Go home"],
            "\"The Treasurer.\"", "reaches into her pouch and retrieves the man's datastick",
            [Heiress, Treasurer, Shepard]
        },
        {
            [.. ToTheShepard, Shepard, "Go home"],
            "\"The Shepard.\"", "The courier hands over the box.",
            [Heiress, Treasurer, Shepard]
        },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public void EveryRoute_IsPickedOnTheMap_AndItsPick_RipplesThrough(
        string[] picks, string answer, string delivered, string[] deliveries)
    {
        var play = Play(picks);

        // Each pick was made on a map. The delivery was picked from the deliveries on offer; after the drive, each
        // map offers only the way on: the report, then home.
        var maps = play.Offers.Where(offer => offer.IsMap).ToList();
        Assert.Equal(picks.Length, maps.Count);
        var delivery = Array.FindIndex(picks, pick => pick.StartsWith("Deliver", StringComparison.Ordinal));
        Assert.Equal(deliveries, maps[delivery].MapOptions.Select(Description));
        Assert.All(maps.Skip(delivery + 1), map => Assert.Single(map.MapOptions));

        // Outside the map, the dialog only ever offers a lone button: a Continue, or at the desk, the answer picked.
        var buttons = play.Offers.Where(offer => !offer.IsMap).Select(offer => Assert.Single(offer.Texts).Text);
        Assert.Equal([answer], buttons.Where(text => text != "Continue"));

        Assert.Contains(play.Lines, line => line.Contains(delivered));
        Assert.True(play.ChapterCompleted);
    }

    private static string Description(MapChoiceOption option) => option.Option.Description;

    [Fact]
    public void TheStory_OpensWithChapterOne()
    {
        var play = Play([]);
        Assert.Equal(new ChapterHeading(1, "The Cover-Up"), StoryScreens.Read(play.Lines[0]));
        Assert.All(play.Lines.Skip(1), line => Assert.Null(StoryScreens.Read(line)));
    }

    private sealed record Playthrough(
        List<string> Lines,
        List<ChoiceOffer> Offers,
        bool ChapterCompleted)
    {
        public ChoiceOffer Offer => Offers[^1];
    }

    /// <summary>
    /// Plays the export from the start, as the game offers its choices: a lone button is pressed, and on the map the
    /// option with the next description of <paramref name="picks"/> is picked. A mission is driven as the game drives
    /// it: the story is saved with the choice made and goes on in a new runtime. It stops at the first map once the
    /// picks run out, or when chapter two opens.
    /// </summary>
    private static Playthrough Play(IEnumerable<string> picks)
    {
        var json = File.ReadAllText(JsonPath);
        var story = Load(json);
        var lines = new List<string>();
        var offers = new List<ChoiceOffer>();
        var next = new Queue<string>(picks);

        while (true)
        {
            while (story.canContinue)
            {
                var line = story.Continue().Trim();
                if (StoryScreens.Read(line) is ChapterHeading { Number: 2 })
                    return new Playthrough(lines, offers, ChapterCompleted: true);
                if (line.Length > 0)
                    lines.Add(line);

            }
            Assert.False(story.hasError);
            if (story.currentChoices.Count == 0)
                return new Playthrough(lines, offers, ChapterCompleted: true);

            var offer = DialogChoices.Sort(
                story.currentChoices.Select(choice => new StoryChoice(choice.index, choice.text, [])), City);
            offers.Add(offer);
            Assert.Empty(offer.Rejections);

            if (!offer.IsMap)
            {
                story.ChooseChoiceIndex(Assert.Single(offer.Texts).Index);
                continue;
            }
            if (next.Count == 0)
                return new Playthrough(lines, offers, ChapterCompleted: false);

            var description = next.Dequeue();
            var pick = Assert.Single(offer.MapOptions, option => Description(option) == description);
            story.ChooseChoiceIndex(pick.Index);
            if (pick.Option.Destination is not null)
            {
                var state = story.state.ToJson();
                story = Load(json);
                story.state.LoadJson(state);
            }
        }
    }

    // Played as Inky plays it: nothing bound, so the fallbacks in functions.ink run.
    private static Ink.Runtime.Story Load(string json) => new(json) { allowExternalFunctionFallbacks = true };
}
