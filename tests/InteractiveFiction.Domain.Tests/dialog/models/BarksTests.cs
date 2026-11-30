using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class BarksTests
{
    private static readonly CharacterId Shepard = new("shepard");

    [Fact]
    public void Read_GivesTheSpeakerAndTheBark()
    {
        var reading = Barks.Read(Shepard, ["bark: mild_surprise"]);

        Assert.Equal(new BarkReading(Shepard, "mild_surprise", null, []), reading);
    }

    [Fact]
    public void Read_GivesNothing_WithoutABarkTag()
    {
        Assert.Equal(new BarkReading(null, null, null, []), Barks.Read(Shepard, ["mood: calm"]));
    }

    [Fact]
    public void Read_BarksNothing_OnNarration_AndWarns()
    {
        var reading = Barks.Read(null, ["bark: mild_surprise"]);

        Assert.Null(reading.Speaker);
        Assert.Null(reading.Bark);
        var warning = Assert.Single(reading.Warnings);
        Assert.Contains("mild_surprise", warning);
        Assert.Contains("narration", warning);
    }

    [Fact]
    public void Read_BarksTheFirstOfSeveral_AndWarns()
    {
        var reading = Barks.Read(Shepard, ["bark: mild_surprise", "bark: laugh"]);

        Assert.Equal(Shepard, reading.Speaker);
        Assert.Equal("mild_surprise", reading.Bark);
        var warning = Assert.Single(reading.Warnings);
        Assert.Contains("laugh", warning);
    }

    [Fact]
    public void Read_SkipsAnEmptyBark_AndWarns()
    {
        var reading = Barks.Read(Shepard, ["bark:", "bark: laugh"]);

        Assert.Equal("laugh", reading.Bark);
        Assert.Contains("without an id", Assert.Single(reading.Warnings));
    }

    [Fact]
    public void Read_BarksNothing_WhenEveryBarkIsEmpty()
    {
        var reading = Barks.Read(Shepard, ["bark"]);

        Assert.Null(reading.Bark);
        Assert.Single(reading.Warnings);
    }

    [Theory]
    [InlineData("bark: bye-2", "bye", 2)]
    [InlineData("bark: bye - 2", "bye", 2)]
    [InlineData("bark: bye-02", "bye", 2)]
    [InlineData("bark: bye-0", "bye", 0)]
    [InlineData("bark: bye_bye_now-3", "bye_bye_now", 3)]
    [InlineData("bark: see-you-2", "see-you", 2)]
    public void Read_GivesTheVariationAfterTheLastDash(string tag, string id, int variation)
    {
        Assert.Equal(new BarkReading(Shepard, id, variation, []), Barks.Read(Shepard, [tag]));
    }

    [Theory]
    [InlineData("bark: bye", "bye")]
    [InlineData("bark: see-you", "see-you")]
    [InlineData("bark: bye-", "bye-")]
    [InlineData("bark: bye-2.5", "bye-2.5")]
    [InlineData("bark: bye-+2", "bye-+2")]
    public void Read_GivesNoVariation_WhenNoIntegerFollowsTheLastDash(string tag, string id)
    {
        Assert.Equal(new BarkReading(Shepard, id, null, []), Barks.Read(Shepard, [tag]));
    }

    [Fact]
    public void Read_SkipsAVariationWithoutAnId_AndWarns()
    {
        var reading = Barks.Read(Shepard, ["bark: -2"]);

        Assert.Null(reading.Bark);
        Assert.Contains("without an id", Assert.Single(reading.Warnings));
    }

    [Fact]
    public void Read_ReadsTheBarkOfACompiledSpeakerLine()
    {
        var runtime = Runtime("""
            #bark: mild_surprise
            SHEPARD: "I didn't expect you would come."
            SHEPARD: "Goodbye, then." #bark: bye-{2}
            -> END
            """);
        var reads = runtime.ReadAll(new InteractiveFiction.World.Models.GameWorld());
        BarkReading Bark(int at) => Barks.Read(DialogLines.Read(reads[at].Text, [Shepard]).Line.Speaker, reads[at].Tags);

        Assert.Equal(new BarkReading(Shepard, "mild_surprise", null, []), Bark(0));
        Assert.Equal(new BarkReading(Shepard, "bye", 2, []), Bark(1));
    }
}
