using InteractiveFiction.Characters.Models;
using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Domain.Tests.voice.models;

/// <summary>Everything the principals say in the game's own campaign, read from its source as the exporters read it.</summary>
public sealed class StoryDialogueScriptTests
{
    private static readonly string Stories = Path.Combine(AppContext.BaseDirectory, "stories");

    private static DialogueScript Read()
    {
        var scan = InkSourceScanner.Scan(Path.Combine(Stories, "story", "story.ink").Replace('\\', '/'),
            path => File.Exists(path) ? File.ReadAllText(path) : null, ["barks.ink"]);
        return DialogueScript.Read(scan);
    }

    [Fact]
    public void TheCampaign_GivesEveryPrincipalLines_WithoutWarnings()
    {
        var script = Read();

        Assert.Empty(script.Warnings);
        Assert.Equal(DialogueScript.Principals, script.Roles);
        Assert.All(DialogueScript.Principals, role => Assert.NotEmpty(script.LinesOf(role)));
        Assert.All(script.Lines, line => Assert.Contains(line.Role, DialogueScript.Principals));
        Assert.DoesNotContain(script.Lines, line => line.Source.StartsWith("barks.ink", StringComparison.Ordinal));
    }

    [Fact]
    public void TheCampaign_SplitsAParagraph_IntoItsQuotes()
    {
        var lines = Read().LinesOf(new CharacterId("heiress"))
            .Where(line => line.Line is "Oh, it's you. Hello." or "I need you to do something.")
            .ToList();

        Assert.Equal(2, lines.Count);
        Assert.All(lines, line =>
        {
            Assert.Equal("two_heiress", line.Location);
            Assert.StartsWith("the_promise/heiress.ink:", line.Source, StringComparison.Ordinal);
            Assert.StartsWith("HEIRESS: The girl pauses her activity. \"Oh, it's you. Hello.\"", line.Paragraph,
                StringComparison.Ordinal);
        });
        Assert.Equal(lines[0].Source, lines[1].Source);
    }

    [Fact]
    public void TheCampaign_LocatesALineInAStitch_ByKnotAndStitch()
    {
        var line = Assert.Single(Read().LinesOf(new CharacterId("courier")), line =>
            line.Line == "Are you Linda?" && line.Source.StartsWith("the_cover_up/shepard.ink:", StringComparison.Ordinal));

        Assert.Equal("one_shepard.deliver_shepard", line.Location);
    }

    [Fact]
    public void TheCampaign_LeavesOutWhatIsNotSaidOutLoud()
    {
        var courier = Read().LinesOf(new CharacterId("courier"));

        Assert.DoesNotContain(courier, line => line.Paragraph.StartsWith("COURIER: 'I can see why,'", StringComparison.Ordinal));
        Assert.All(courier, line => Assert.DoesNotContain('"', line.Line));
    }
}
