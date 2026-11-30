using System.Collections.Immutable;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.story.models;

public sealed class ChoiceTextTests
{
    private static readonly ChoiceTextFormat Two = new(
        "TRIP:", "trip", ["start", "end"], ImmutableHashSet.Create(StringComparer.Ordinal, "time", "pay"));

    private static ChoiceTextRead.Read Read(string text) =>
        Assert.IsType<ChoiceTextRead.Read>(ChoiceText.Read(text, Two));

    private static string Failure(string text) =>
        Assert.IsType<ChoiceTextRead.Failed>(ChoiceText.Read(text, Two)).Reason;

    [Theory]
    [InlineData("TRIP: a b Go there")]
    [InlineData("TRIP:a b Go there")]
    [InlineData("  TRIP:   a   b   Go there  ")]
    [InlineData("\tTRIP: a b Go there\n")]
    public void Read_GivesTheIds_AndTheDescription(string text)
    {
        var read = Read(text);

        Assert.Equal(["a", "b"], read.Ids);
        Assert.Equal("Go there", read.Description);
        Assert.Empty(read.Arguments.Values);
    }

    [Fact]
    public void Read_KeepsTheDescriptionAsWritten_BetweenItsFirstAndLastWord()
    {
        Assert.Equal("Talk  to   \"Kimi\", now!", Read("TRIP: a b Talk  to   \"Kimi\", now!  time:5").Description);
    }

    [Fact]
    public void Read_GivesTheArguments_AtTheEnd_InAnyOrder()
    {
        var read = Read("TRIP: a b Go there pay:5 time:90");

        Assert.Equal("Go there", read.Description);
        Assert.True(read.Arguments.TryGet("time", out var time));
        Assert.Equal("90", time);
        Assert.True(read.Arguments.TryGet("pay", out var pay));
        Assert.Equal("5", pay);
    }

    [Fact]
    public void Read_TakesAColonInsideTheDescription_ForPartOfIt()
    {
        Assert.Equal("Meet at 10:00 sharp", Read("TRIP: a b Meet at 10:00 sharp").Description);
    }

    [Theory]
    [InlineData("Go to a")]
    [InlineData("")]
    [InlineData("trip: a b Go")]
    [InlineData("Go TRIP: a b Go")]
    [InlineData("TRIP a b Go")]
    public void Read_GivesNull_ForTextInAnotherFormat(string text)
    {
        Assert.Null(ChoiceText.Read(text, Two));
    }

    [Theory]
    [InlineData("TRIP:", "names no start")]
    [InlineData("TRIP:   ", "names no start")]
    [InlineData("TRIP: a", "names no end")]
    [InlineData("TRIP: time:5", "\"time:5\" is an argument")]
    [InlineData("TRIP: a time:5", "\"time:5\" is an argument")]
    [InlineData("TRIP: a b", "no description")]
    [InlineData("TRIP: a b time:5", "no description")]
    [InlineData("TRIP: a b Go tme:5", "\"tme\"")]
    [InlineData("TRIP: a b Go time:1 time:2", "more than once")]
    [InlineData("TRIP: a b Go time:", "no value")]
    [InlineData("TRIP: a b Go at 10:00", "\"10\"")]
    public void Read_SaysWhy_ForTextInTheFormatItCannotRead(string text, string reason)
    {
        Assert.Contains(reason, Failure(text));
    }

    [Fact]
    public void Read_NamesTheSubject_InItsReasons()
    {
        Assert.StartsWith("The trip", Failure("TRIP: a b"));
    }
}
