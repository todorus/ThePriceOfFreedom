using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>
/// <c>content/stories/bark_test/</c>: a story to hear barks with in the game. Each choice of its hub is a scene that barks
/// in one way; these tests check every line barks what it says it does.
/// </summary>
public sealed class BarkTestStoryTests
{
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "stories", "bark_test");
    private static readonly string SourcePath = Path.Combine(Directory, "story.ink");
    private static readonly string JsonPath = Path.Combine(Directory, "story.ink.json");

    private static readonly CharacterId[] Speakers = [new("courier"), new("shepard")];

    /// <summary>The placeholder barks every character has (<c>content/characters/_general/barks/</c>).</summary>
    private static readonly string[] Library =
    [
        "alrighty_then", "another_time", "bye", "bye_bye", "bye_bye_now", "fair_well", "good_bye", "hello", "hey", "hi",
        "hiyah", "howdy", "is_that_so", "no", "thank_you", "thanks", "what_should_i_do", "what_to_do",
        "when_we_next_meet",
    ];

    private const int HubChoices = 8;

    /// <summary>One line of a scene: its bark as <c>speaker id</c> or <c>speaker id-variation</c>, if any, and how many warnings it gives.</summary>
    private sealed record Line(string Text, string? Bark, int Warnings);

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

    public static TheoryData<int, string[]> Scenes() => new()
    {
        { 0, ["shepard bye", "shepard bye", "shepard bye", "courier hiyah"] },
        { 1, ["courier hiyah-1", "courier hiyah-2", "courier hiyah-3", "courier hiyah-4", "courier hiyah-2"] },
        { 2, ["shepard bye-0", "shepard bye-1", "shepard bye-9", "shepard bye-3"] },
        { 3, ["shepard hello-1", "shepard hello-2", "courier howdy", "shepard no-1"] },
        { 4, ["courier thanks-1", "courier thanks-2", "courier thanks-3", "shepard hello", "shepard good_bye"] },
        { 5, Library.Select((id, at) => $"{(at % 2 == 0 ? "shepard" : "courier")} {id}").ToArray() },
        { 6, ["shepard mild_surprise", "courier hi-1"] },
        { 7, ["shepard when_we_next_meet"] },
    };

    [Theory]
    [MemberData(nameof(Scenes))]
    public void EveryScene_BarksWhatItSays(int choice, string[] barks)
    {
        Assert.Equal(barks, Play(choice).Where(line => line.Bark is not null).Select(line => line.Bark!));
    }

    [Fact]
    public void OnlyTheMistakes_Warn()
    {
        for (var choice = 0; choice < HubChoices; choice++)
        {
            var warnings = Play(choice).Sum(line => line.Warnings);
            // The mistakes: a bark on narration, two barks on one line and a bark without an id. A bark no one has
            // only warns when it is played.
            Assert.Equal(choice == 6 ? 3 : 0, warnings);
        }
    }

    [Fact]
    public void ALineWithItsTagBelow_BarksNothing_AndTheNextLineBarksIt()
    {
        var lines = Play(3);
        var below = lines.FindIndex(line => line.Text.Contains("belongs to the next line"));

        Assert.Null(lines[below].Bark);
        Assert.Equal("shepard no-1", lines[below + 1].Bark);
    }

    [Fact]
    public void EveryBark_OutsideTheMistakes_IsInTheLibrary()
    {
        var ids = Enumerable.Range(0, HubChoices).Where(choice => choice != 6)
            .SelectMany(Play)
            .Select(line => line.Bark?.Split(' ')[1].Split('-')[0])
            .OfType<string>()
            .Distinct();

        Assert.All(ids, id => Assert.Contains(id, Library));
    }

    /// <summary>
    /// Plays one choice of the hub, picking <c>Next</c> whenever it is offered, until the story is back at the hub or
    /// ends, and reads every line's bark as the dialog does.
    /// </summary>
    private static List<Line> Play(int choice)
    {
        var world = new GameWorld();
        var runtime = new StoryRuntime("bark_test", File.ReadAllText(JsonPath));
        runtime.ReadAll(world);
        Assert.Equal(HubChoices, runtime.Choices.Count);
        runtime.Choose(choice);

        var lines = new List<Line>();
        for (var step = 0; step < 200; step++)
        {
            foreach (var read in runtime.ReadAll(world).Where(read => read.Text.Length > 0))
            {
                var speaker = DialogLines.Read(read.Text, Speakers).Line.Speaker;
                var bark = Barks.Read(speaker, read.Tags);
                var written = bark is { Speaker: { } who, Bark: { } id }
                    ? $"{who} {id}{(bark.Variation is { } variation ? $"-{variation}" : "")}"
                    : null;
                lines.Add(new Line(read.Text, written, bark.Warnings.Count));
            }

            if (runtime.HasEnded || runtime.Choices.Count == HubChoices)
                return lines;
            Assert.Equal(["Next"], runtime.Choices.Select(offered => offered.Text));
            runtime.Choose(0);
        }
        throw new InvalidOperationException($"Choice {choice} never got back to the hub.");
    }
}
