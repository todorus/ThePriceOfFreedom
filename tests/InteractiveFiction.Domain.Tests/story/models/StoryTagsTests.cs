using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.story.models;

public sealed class StoryTagsTests
{
    [Theory]
    [InlineData("bark: calm")]
    [InlineData("bark:calm")]
    [InlineData("BARK : calm ")]
    [InlineData(" Bark:   calm")]
    public void Values_TrimsTheValue_AndMatchesTheKeyWhateverItsCapitalisation(string tag)
    {
        Assert.Equal(["calm"], StoryTags.Values([tag], "bark"));
    }

    [Fact]
    public void Values_GivesEveryValueOfTheKey_InOrder_AndSkipsOtherKeys()
    {
        Assert.Equal(
            ["calm", "angry"],
            StoryTags.Values(["bark: calm", "mood: tense", "risky", "bark: angry"], "bark"));
    }

    [Fact]
    public void Values_KeepsColonsInTheValue()
    {
        Assert.Equal(["a:b"], StoryTags.Values(["bark: a:b"], "bark"));
    }

    [Theory]
    [InlineData("bark")]
    [InlineData("bark:")]
    [InlineData("bark:   ")]
    public void Values_GivesTheEmptyValue_ForATagWithoutOne(string tag)
    {
        Assert.Equal([""], StoryTags.Values([tag], "bark"));
    }

    [Theory]
    [InlineData("barks: calm")]
    [InlineData("calm bark")]
    [InlineData("mood: bark")]
    public void Values_GivesNothing_ForOtherKeys(string tag)
    {
        Assert.Empty(StoryTags.Values([tag], "bark"));
    }
}
