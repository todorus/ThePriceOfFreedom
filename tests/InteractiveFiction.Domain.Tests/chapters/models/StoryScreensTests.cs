using InteractiveFiction.Chapters.Models;

namespace InteractiveFiction.Domain.Tests.chapters.models;

public sealed class StoryScreensTests
{
    [Theory]
    [InlineData("CHAPTER 1: The Cover-Up", 1, "The Cover-Up")]
    [InlineData("CHAPTER 12:Blackout", 12, "Blackout")]
    [InlineData("  CHAPTER 3 :  A title: with a colon  \n", 3, "A title: with a colon")]
    [InlineData("CHAPTER  007: Spaces", 7, "Spaces")]
    public void Read_AChapterHeading(string text, int number, string title)
    {
        Assert.Equal(new ChapterHeading(number, title), StoryScreens.Read(text));
    }

    [Fact]
    public void ChapterHeading_ShowsTheNumberInCapitals()
    {
        Assert.Equal("CHAPTER 2", new ChapterHeading(2, "Title").Heading);
    }

    [Theory]
    [InlineData("POWERSHIFT")]
    [InlineData("   POWERSHIFT  ")]
    [InlineData("\tPOWERSHIFT\n")]
    public void Read_APowerShift_WithWhitespaceTrimmed(string text)
    {
        Assert.Same(PowerShift.Instance, StoryScreens.Read(text));
    }

    [Theory]
    [InlineData("CHAPTER 1:")]
    [InlineData("CHAPTER 1:   ")]
    [InlineData("CHAPTER one: The Cover-Up")]
    [InlineData("CHAPTER 1 The Cover-Up")]
    [InlineData("CHAPTER -1: Negative")]
    [InlineData("CHAPTER 99999999999: Too large")]
    [InlineData("POWERSHIFT now")]
    [InlineData("POWERSHIFTING")]
    public void Read_AMalformedScreen_WithAReason(string text)
    {
        var screen = Assert.IsType<MalformedScreen>(StoryScreens.Read(text));
        Assert.NotEmpty(screen.Reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("The courier rides on.")]
    [InlineData("Chapter 1: lower case is narration")]
    [InlineData("CHAPTERS of her life")]
    [InlineData("powershift")]
    [InlineData("MECHANIC: \"POWERSHIFT\"")]
    [InlineData("The CHAPTER 1: ends")]
    public void Read_NothingForAnOrdinaryLine(string text)
    {
        Assert.Null(StoryScreens.Read(text));
    }
}
