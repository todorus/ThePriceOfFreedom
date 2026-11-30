using InteractiveFiction.Credits.Models;

namespace InteractiveFiction.Domain.Tests.credits.models;

public sealed class GameCreditsTests
{
    [Fact]
    public void TheCredits_KeepTheirOrderAndTrimEveryText()
    {
        var reading = GameCredits.Of("  The Price of Freedom ", " a game by ", [
            new Credit(" Writing ", " Ada "),
            new Credit("Music", "Grace"),
        ]);

        Assert.Equal("The Price of Freedom", reading.Credits.Title);
        Assert.Equal("a game by", reading.Credits.Subtitle);
        Assert.Equal([new Credit("Writing", "Ada"), new Credit("Music", "Grace")], reading.Credits.People);
        Assert.Empty(reading.Warnings);
    }

    [Fact]
    public void AnEntryWithoutAName_IsLeftOutWithAWarning()
    {
        var reading = GameCredits.Of("Title", "a game by", [
            new Credit("Writing", "Ada"),
            new Credit("Art", "  "),
            null,
            new Credit("Music", "Grace"),
        ]);

        Assert.Equal([new Credit("Writing", "Ada"), new Credit("Music", "Grace")], reading.Credits.People);
        Assert.Equal(2, reading.Warnings.Count);
        Assert.Contains("Credit 2", reading.Warnings[0]);
        Assert.Contains("Credit 3", reading.Warnings[1]);
    }

    [Fact]
    public void AnEntryWithoutARole_IsKeptWithAnEmptyRole()
    {
        var reading = GameCredits.Of("Title", "a game by", [new Credit(null!, "Ada")]);

        Assert.Equal([new Credit("", "Ada")], reading.Credits.People);
        Assert.Empty(reading.Warnings);
    }

    [Fact]
    public void AMissingTitle_ReadsAsEmpty()
    {
        var reading = GameCredits.Of(null, null, []);

        Assert.Equal("", reading.Credits.Title);
        Assert.Equal("", reading.Credits.Subtitle);
        Assert.Empty(reading.Credits.People);
    }

    [Fact]
    public void TheSources_TellWhereEachCreditKeptWasWritten()
    {
        var reading = GameCredits.Of("Title", "a game by", [
            new Credit("Writing", "Ada"),
            new Credit("Art", ""),
            null,
            new Credit("Music", "Grace"),
        ]);

        Assert.Equal([0, 3], reading.Sources);
        Assert.Equal(reading.Credits.People.Count, reading.Sources.Count);
    }

    [Fact]
    public void TheSides_SwapWithEveryCredit_StartingWithTheTextOnTheLeft()
    {
        Assert.False(GameCredits.IsMirrored(0));
        Assert.True(GameCredits.IsMirrored(1));
        Assert.False(GameCredits.IsMirrored(2));
        Assert.True(GameCredits.IsMirrored(3));
    }
}
