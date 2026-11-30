using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>
/// <c>content/stories/story/barks.ink</c>: a reference of the barks for writers, with working examples in a knot
/// the story never diverts to. These tests check the examples bark what their comments say, and that the reference
/// stays out of the story's way.
/// </summary>
public sealed class StoryBarkReferenceTests
{
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "stories", "story");
    private const string Knot = "bark_reference";

    private static readonly CharacterId[] Speakers = [new("courier"), new("mechanic")];

    /// <summary>The placeholder barks every character has (<c>content/characters/_general/barks/</c>).</summary>
    private static readonly string[] Library =
    [
        "alrighty_then", "another_time", "bye", "bye_bye", "bye_bye_now", "fair_well", "good_bye", "hello", "hey", "hi",
        "hiyah", "howdy", "is_that_so", "no", "thank_you", "thanks", "what_should_i_do", "what_to_do",
        "when_we_next_meet",
    ];

    [Fact]
    public void TheExamples_BarkWhatTheySay()
    {
        string[] expected =
        [
            "mechanic bye", "courier hello-2", "mechanic thanks-3",
            "courier alrighty_then", "mechanic another_time", "courier bye_bye", "mechanic bye_bye_now",
            "courier fair_well", "mechanic good_bye", "courier hey", "mechanic hi", "courier hiyah", "mechanic howdy",
            "courier is_that_so", "mechanic no", "courier thank_you", "mechanic what_should_i_do", "courier what_to_do",
            "mechanic when_we_next_meet",
            "courier hey", "mechanic hi-1", "mechanic hi-2", "courier another_time",
        ];

        Assert.Equal(expected, Play().Select(line => line.Bark));
    }

    [Fact]
    public void EveryLine_Barks_WithoutWarnings()
    {
        Assert.All(Play(), line =>
        {
            Assert.NotNull(line.Bark);
            Assert.Equal(0, line.Warnings);
        });
    }

    [Fact]
    public void TheExamples_UseTheWholeLibrary_AndNothingElse()
    {
        var ids = Play().Select(line => line.Bark!.Split(' ')[1].Split('-')[0]).Distinct().Order(StringComparer.Ordinal);

        Assert.Equal(Library, ids);
    }

    [Fact]
    public void NoOtherFile_DivertsToTheReference()
    {
        var files = System.IO.Directory.GetFiles(Directory, "*.ink", SearchOption.AllDirectories)
            .Where(file => Path.GetFileName(file) != "barks.ink");

        Assert.All(files, file => Assert.DoesNotContain(Knot, File.ReadAllText(file)));
    }

    [Fact]
    public void TheStory_StillStartsWithChapterOne()
    {
        var story = Story();

        Assert.StartsWith("CHAPTER 1: The Cover-Up\nREPORTER: \"Good morning", story.ContinueMaximally());
    }

    private sealed record Line(string Text, string? Bark, int Warnings);

    private static Ink.Runtime.Story Story() =>
        new(Json(File.ReadAllText(Path.Combine(Directory, "story.ink")), Directory))
        {
            allowExternalFunctionFallbacks = true,
        };

    /// <summary>Plays the reference knot and reads every line's bark as the dialog does.</summary>
    private static List<Line> Play()
    {
        var story = Story();
        story.ChoosePathString(Knot);

        var lines = new List<Line>();
        while (story.canContinue)
        {
            var text = story.Continue().Trim();
            if (text.Length == 0)
                continue;
            var speaker = DialogLines.Read(text, Speakers).Line.Speaker;
            var bark = Barks.Read(speaker, story.currentTags ?? []);
            var written = bark is { Speaker: { } who, Bark: { } id }
                ? $"{who} {id}{(bark.Variation is { } variation ? $"-{variation}" : "")}"
                : null;
            lines.Add(new Line(text, written, bark.Warnings.Count));
        }

        Assert.Empty(story.currentChoices);
        return lines;
    }
}
