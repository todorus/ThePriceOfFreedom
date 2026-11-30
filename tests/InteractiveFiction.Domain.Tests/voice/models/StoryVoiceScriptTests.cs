using InteractiveFiction.Characters.Models;
using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Domain.Tests.voice.models;

/// <summary>The voice script of the game's own stories, read from their source as the editor plugin reads them.</summary>
public sealed class StoryVoiceScriptTests
{
    private static readonly string Stories = Path.Combine(AppContext.BaseDirectory, "stories");

    /// <summary>The characters in <c>content/characters/character_registry.tres</c>.</summary>
    private static readonly CharacterId[] Characters =
    [
        new("courier"), new("father"), new("heiress"), new("mechanic"), new("reporter"), new("shepard"),
        new("treasurer"),
    ];

    private static VoiceScript Read(string story, params string[] excluded)
    {
        var scan = InkSourceScanner.Scan(Path.Combine(Stories, story, "story.ink").Replace('\\', '/'),
            path => File.Exists(path) ? File.ReadAllText(path) : null, excluded);
        return VoiceScript.Read(scan, Characters);
    }

    [Fact]
    public void TheCampaign_WithoutItsBarkReference_ReadsEveryChapter_WithoutWarnings()
    {
        var scan = InkSourceScanner.Scan(Path.Combine(Stories, "story", "story.ink").Replace('\\', '/'),
            path => File.Exists(path) ? File.ReadAllText(path) : null, ["barks.ink"]);

        Assert.Empty(scan.Warnings);
        Assert.DoesNotContain(scan.Paragraphs, paragraph => paragraph.File == "barks.ink");
        Assert.Contains(scan.Paragraphs, paragraph => paragraph.File == "the_cover_up/shepard.ink");
        Assert.Contains(scan.Paragraphs, paragraph =>
            paragraph.Text == "SHEPARD: The Shepard smiles. \"A mercy. It is sad that my niece and brother behave as if incapable of it.\"" && paragraph.Knot == "one_shepard");
        foreach (var chapter in new[] { "the_cover_up", "the_promise", "the_price", "the_betrayal" })
            Assert.Contains(scan.Paragraphs, paragraph => paragraph.File.StartsWith(chapter + "/", StringComparison.Ordinal));
        Assert.DoesNotContain(scan.Paragraphs, paragraph => paragraph.Text.StartsWith('+') ||
                                                            paragraph.Text.StartsWith('~') ||
                                                            paragraph.Text.StartsWith("//"));
    }

    [Fact]
    public void TheCampaign_BarkReference_GivesTheLinesItsExamplesBark()
    {
        var scan = InkSourceScanner.Scan(Path.Combine(Stories, "story", "barks.ink").Replace('\\', '/'),
            path => File.Exists(path) ? File.ReadAllText(path) : null, []);
        var script = VoiceScript.Read(scan, Characters);

        Assert.Empty(script.Warnings);
        Assert.All(script.Lines, line => Assert.Equal("barks.ink", line.Source.Split(':')[0]));
        Assert.Equal(
        [
            "mechanic bye", "courier hello-2", "mechanic thanks-3",
            "courier alrighty_then", "mechanic another_time", "courier bye_bye", "mechanic bye_bye_now",
            "courier fair_well", "mechanic good_bye", "courier hey", "mechanic hi", "courier hiyah", "mechanic howdy",
            "courier is_that_so", "mechanic no", "courier thank_you", "mechanic what_should_i_do", "courier what_to_do",
            "mechanic when_we_next_meet",
            "courier {greeting}", "mechanic hi-{greet}", "courier another_time",
        ], script.Lines.Select(line => $"{line.Role.Value} {line.Tag}"));
        Assert.Equal([new CharacterId("courier"), new CharacterId("mechanic")], script.Roles);
    }

    [Fact]
    public void TheCampaign_BarkReference_IsLeftOut_WhenExcluded()
    {
        Assert.DoesNotContain(Read("story", "barks.ink").Lines, line => line.Source.StartsWith("barks.ink"));
    }

    [Theory]
    [InlineData("the_cover_up/mechanic.ink:", "mechanic", "thats_right", "That's right.")]
    [InlineData("the_promise/heiress.ink:", "heiress", "i_need_you", "Oh, it's you. Hello. I need you to do something.")]
    [InlineData("the_price/heiress.ink:", "courier", "here_for_the_job", "What do you need me to do?")]
    public void TheCampaign_ExportsItsAuthoredBarks_WithSourceAndContext(string file, string role, string tag, string speech)
    {
        var script = Read("story", "barks.ink");
        var line = Assert.Single(script.Lines, line => line.Source.StartsWith(file, StringComparison.Ordinal) &&
                                                      line.Role.Value == role && line.Tag == tag);
        Assert.Equal(speech, line.Line);
        Assert.Contains("> " + role.ToUpperInvariant() + ":", line.Context);
        Assert.Contains(speech.Split('.')[0], line.Context);
        Assert.Contains(speech, script.CsvFor(new CharacterId(role)));
    }

    [Fact]
    public void TheCampaign_HasNoBarkTagMistakes()
    {
        var script = Read("story", "barks.ink");
        Assert.Empty(script.Warnings);
        Assert.DoesNotContain(script.Lines, line => line.Source.StartsWith("barks.ink:", StringComparison.Ordinal));
    }

    /// <summary>The principals whose bark sheets are in <c>content/characters/&lt;folder&gt;/bark_sheets/</c>.</summary>
    public static TheoryData<string, string> Principals => new()
    {
        { "Courier", "courier" }, { "Father", "father" }, { "Heiress", "heiress" }, { "Mechanic", "mechanic" },
        { "Shepard", "shepard" }, { "Treasurer", "treasurer" },
    };

    [Theory]
    [MemberData(nameof(Principals))]
    public void TheCampaign_BarksEveryParagraph_AsItsSpeakersBarkSheetSays(string folder, string role)
    {
        var sheet = Sheet(folder, "bark_lines.csv");
        Assert.Equal(folder == "Mechanic"
            ? ["Location", "Source", "Line", "Bark Id", "Bark Line"]
            : ["Location", "Scene", "Source", "Line", "Bark Id", "Bark Line"], sheet[0]);
        int source = Array.IndexOf(sheet[0], "Source"), bark = Array.IndexOf(sheet[0], "Bark Id");
        var expected = sheet.Skip(1).Select(row => $"{row[source]} {row[bark]}").ToArray();
        Assert.NotEmpty(expected);

        var actual = Read("story", "barks.ink").LinesOf(new CharacterId(role))
            .Select(line => $"{line.Source} {line.Tag}");

        Assert.Equal(expected, actual);
    }

    /// <summary>The principals whose sheets say where each line is said: all but the Mechanic, who is always with Red.</summary>
    public static TheoryData<string> PrincipalsWithScenes => new() { "Courier", "Father", "Heiress", "Shepard", "Treasurer" };

    /// <summary>The scene of a paragraph of a character, from where it is in the story (see <c>src/characters/docs/barks.md</c>).</summary>
    private static string SceneOf(string folder, string location, string source)
    {
        if (folder == "Heiress" && source is "the_price/intro.ink:45" or "the_price/intro.ink:57" or "the_price/intro.ink:107" or
            "the_price/intro.ink:115" or "the_price/intro.ink:131" or "the_price/intro.ink:143" or "the_price/intro.ink:155" or
            "the_betrayal/intro.ink:228")
            return "Boardroom - Emotional";
        if (folder == "Heiress" && source is "the_price/heiress.ink:15" or "the_price/heiress.ink:27" or "the_price/heiress.ink:36" or
            "the_price/heiress.ink:73" or "the_price/heiress.ink:85" or "the_price/heiress.ink:99" or
            "the_betrayal/heiress.ink:380" or "the_betrayal/heiress.ink:392" or "the_betrayal/heiress.ink:404" or
            "the_betrayal/heiress.ink:418" or "the_betrayal/heiress.ink:438")
            return "Private meeting - Emotional";
        if (source is "the_price/intro.ink:13" or "the_price/intro.ink:21")
            return "TV interview";
        if (source is "the_betrayal/chapter_four.ink:33" or "the_betrayal/chapter_four.ink:49" or
            "the_betrayal/chapter_four.ink:63" or "the_betrayal/chapter_four.ink:75" or "the_betrayal/chapter_four.ink:89")
            return "With Damon - Emotional";
        var knot = location.Split('.')[0];
        if (location is "one_intro.boardroom" or "two_intro.boardroom" || knot is "three_intro" or "four_intro")
            return "Boardroom";
        if (knot.EndsWith("_mechanic", StringComparison.Ordinal) ||
            (knot.StartsWith("chapter_", StringComparison.Ordinal) && location.EndsWith(".close", StringComparison.Ordinal)))
            return "With Damon";
        return "Private meeting";
    }

    [Theory]
    [MemberData(nameof(PrincipalsWithScenes))]
    public void TheCampaign_BarkSheets_GiveEachLineItsScene_AndEachBarkTheSceneItIsRecordedFor(string folder)
    {
        var lines = Sheet(folder, "bark_lines.csv");
        foreach (var row in lines.Skip(1))
            Assert.True(SceneOf(folder, row[0], row[2]) == row[1],
                $"{folder} {row[2]} is in '{row[1]}', not '{SceneOf(folder, row[0], row[2])}'.");

        var barks = Sheet(folder, "barks.csv");
        Assert.Equal(["Bark Id", "Line", "Direction", "Scene", "From", "Lines Covered"], barks[0]);
        foreach (var row in barks.Skip(1))
        {
            var covered = lines.Skip(1).Where(line => line[4] == row[0]).ToArray();
            var expected = RecordedScene(row[4], covered.Select(line => (Source: line[2], Scene: line[1])).ToArray());
            Assert.True(expected == row[3], $"{folder}'s bark '{row[0]}' is recorded for '{row[3]}', not '{expected}'.");

            // A bark is one recording, so its lines are all emotional or none of them are.
            var emotional = covered.Select(line => line[1].EndsWith(" - Emotional", StringComparison.Ordinal)).Distinct().Count();
            Assert.True(emotional <= 1, $"{folder}'s bark '{row[0]}' mixes emotional and other scenes.");
        }
    }

    /// <summary>
    /// The one scene a bark is recorded for: its lines' scene, or, when they are in several, the private meeting for a
    /// take that plays both with a corpo and with Damon, else the scene of the line its words come from, else the scene
    /// most of its lines are in. Empty for a bark no line takes.
    /// </summary>
    private static string RecordedScene(string from, (string Source, string Scene)[] lines)
    {
        var scenes = lines.Select(line => line.Scene).Distinct().ToArray();
        if (scenes.Length <= 1)
            return scenes.SingleOrDefault() ?? "";
        if (scenes.Order(StringComparer.Ordinal).SequenceEqual(["Private meeting", "With Damon"]))
            return "Private meeting";
        var origin = lines.Where(line => line.Source == from).Select(line => line.Scene).FirstOrDefault();
        return origin ?? scenes.Order(StringComparer.Ordinal)
            .MaxBy(scene => lines.Count(line => line.Scene == scene))!;
    }

    private static string[][] Sheet(string folder, string name) =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "characters", folder, "bark_sheets", name))
            .Where(row => row.Length > 0).Select(Fields).ToArray();

    /// <summary>The fields of one row of a bark sheet: comma separated, quoted when they hold a comma or quote.</summary>
    private static string[] Fields(string row)
    {
        var fields = new List<string>();
        var field = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < row.Length; i++)
        {
            var c = row[i];
            if (quoted && c == '"' && i + 1 < row.Length && row[i + 1] == '"')
                field.Append(row[++i]);
            else if (c == '"')
                quoted = !quoted;
            else if (c == ',' && !quoted)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else
                field.Append(c);
        }
        fields.Add(field.ToString());
        fields[0] = fields[0].TrimStart('\uFEFF');
        return fields.ToArray();
    }

    [Fact]
    public void TheBarkTest_GivesEveryBarkedLine_AndWarnsAboutItsMistakes()
    {
        var script = Read("bark_test");

        var placement = script.Lines.Where(line => line.Tag is "howdy" or "no-1")
            .Select(line => $"{line.Role.Value} {line.Tag} {line.Line}")
            .Take(2);
        Assert.Equal(["courier howdy Howdy.", "shepard no-1 No."], placement);

        Assert.Contains(script.Lines, line => line.Tag == "thanks-{thanks_number}" && line.IsDynamic);
        Assert.Contains(script.Lines, line => line.Tag == "mild_surprise" && line.Role == new CharacterId("shepard"));
        Assert.Equal(3, script.Warnings.Count); // Narration, two barks on a line, and a tag without an id.
        Assert.Equal("shepard when_we_next_meet", $"{script.Lines[^1].Role.Value} {script.Lines[^1].Tag}");
    }
}
