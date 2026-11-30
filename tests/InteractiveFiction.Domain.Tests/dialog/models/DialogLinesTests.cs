using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class DialogLinesTests
{
    private static readonly CharacterId Claire = new("claire");
    private static readonly CharacterId[] Characters = [Claire, new("dray")];

    private static LineSpan Speech(string text) => new(text, IsSpeech: true);

    private static LineSpan Narration(string text) => new(text, IsSpeech: false);

    [Fact]
    public void Read_GivesTheSpeakerAndTheTextWithoutThePrefix()
    {
        var reading = DialogLines.Read(
            "CLAIRE: Claire looks pensive, but then suddenly speaks up \"I hope I can trust you with this\" and locks her gaze upon you.",
            Characters);

        Assert.Null(reading.Warning);
        Assert.Equal(Claire, reading.Line.Speaker);
        Assert.Equal(
            [
                Narration("Claire looks pensive, but then suddenly speaks up "),
                Speech("\"I hope I can trust you with this\""),
                Narration(" and locks her gaze upon you."),
            ],
            reading.Line.Spans);
    }

    [Theory]
    [InlineData("CLAIRE: Hello.")]
    [InlineData("claire: Hello.")]
    [InlineData("Claire:Hello.")]
    [InlineData("  ClAiRe  :   Hello.")]
    public void Read_MatchesTheIdWhateverItsCapitalisation(string text)
    {
        var reading = DialogLines.Read(text, Characters);

        Assert.Equal(Claire, reading.Line.Speaker);
        Assert.Equal("Hello.", reading.Line.Text);
        Assert.Null(reading.Warning);
    }

    [Fact]
    public void Read_GivesTheWorldsSpellingOfTheId()
    {
        var reading = DialogLines.Read("CLAIRE: Hello.", [new CharacterId("Claire")]);

        Assert.Equal(new CharacterId("Claire"), reading.Line.Speaker);
    }

    [Fact]
    public void Read_PrefersTheExactId_OverOnesThatDifferInCase()
    {
        var reading = DialogLines.Read("Claire: Hello.", [new CharacterId("claire"), new CharacterId("Claire")]);

        Assert.Equal(new CharacterId("Claire"), reading.Line.Speaker);
        Assert.Null(reading.Warning);
    }

    [Theory]
    [InlineData("The rain falls on the neon.")]
    [InlineData("\"Hello,\" she says.")]
    [InlineData("")]
    [InlineData("It is 12:30.")]
    public void Read_GivesNarration_WithoutAPrefix(string text)
    {
        var reading = DialogLines.Read(text, Characters);

        Assert.Null(reading.Line.Speaker);
        Assert.Equal(text, reading.Line.Text);
        Assert.Null(reading.Warning);
    }

    [Theory]
    [InlineData("Note: the door is locked.")]
    [InlineData("CLAIRR: Hello.")]
    public void Read_KeepsAPrefixThatNamesNoCharacter_AsNarration_AndWarns(string text)
    {
        var reading = DialogLines.Read(text, Characters);

        Assert.Null(reading.Line.Speaker);
        Assert.Equal(text, reading.Line.Text);
        Assert.NotNull(reading.Warning);
    }

    [Fact]
    public void Read_KeepsAPrefixThatNamesSeveralCharacters_AsNarration_AndWarns()
    {
        var reading = DialogLines.Read("CLAIRE: Hello.", [new CharacterId("claire"), new CharacterId("Claire")]);

        Assert.Null(reading.Line.Speaker);
        Assert.Equal("CLAIRE: Hello.", reading.Line.Text);
        Assert.Contains("several", reading.Warning);
    }

    [Fact]
    public void Read_GivesASpeakerWithNoText_ForAPrefixAlone()
    {
        var reading = DialogLines.Read("CLAIRE:", Characters);

        Assert.Equal(Claire, reading.Line.Speaker);
        Assert.Empty(reading.Line.Spans);
    }

    [Fact]
    public void Spans_GiveNarration_WithoutQuotes()
    {
        Assert.Equal([Narration("She nods.")], DialogLines.Spans("She nods."));
    }

    [Fact]
    public void Spans_KeepTheQuoteMarksInTheSpeech()
    {
        Assert.Equal([Speech("\"Go.\"")], DialogLines.Spans("\"Go.\""));
    }

    [Fact]
    public void Spans_ReadSeveralQuotes()
    {
        Assert.Equal(
            [Speech("\"Go,\""), Narration(" she says. "), Speech("\"Now.\"")],
            DialogLines.Spans("\"Go,\" she says. \"Now.\""));
    }

    [Fact]
    public void Spans_ReadCurlyQuotes()
    {
        Assert.Equal(
            [Narration("She says "), Speech("“Go \"now\"”"), Narration(".")],
            DialogLines.Spans("She says “Go \"now\"”."));
    }

    [Fact]
    public void Spans_RunAnUnclosedQuote_ToTheEnd()
    {
        Assert.Equal([Narration("She says "), Speech("\"Go on")], DialogLines.Spans("She says \"Go on"));
    }

    [Fact]
    public void Spans_GiveNothing_ForEmptyText()
    {
        Assert.Empty(DialogLines.Spans(""));
    }
}
