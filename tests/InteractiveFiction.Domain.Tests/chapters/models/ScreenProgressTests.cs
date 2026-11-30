using InteractiveFiction.Chapters.Models;

namespace InteractiveFiction.Domain.Tests.chapters.models;

public sealed class ScreenProgressTests
{
    private static readonly ScreenProgress Shown = new("story", 4);

    [Fact]
    public void AScreenWithoutRequests_FinishesWithItsAnimation()
    {
        Assert.False(Shown.IsFinished);
        Assert.True(Shown.AnimationFinished().IsFinished);
    }

    [Fact]
    public void AScreenWaitsForItsAnswer_AfterItsAnimation()
    {
        var animated = Shown.Request("read#1").AnimationFinished();

        Assert.False(animated.IsFinished);
        Assert.True(animated.Answered("read#1").IsFinished);
    }

    [Fact]
    public void AScreenWaitsForItsAnimation_AfterItsAnswer()
    {
        var answered = Shown.Request("read#1").Answered("read#1");

        Assert.False(answered.IsFinished);
        Assert.True(answered.AnimationFinished().IsFinished);
    }

    [Fact]
    public void AnAnswerToAnotherRequest_ChangesNothing()
    {
        var waiting = Shown.Request("write#2").AnimationFinished();

        Assert.False(waiting.Awaits("read#1"));
        Assert.Equal(waiting, waiting.Answered("read#1"));
        Assert.False(waiting.Answered("read#1").IsFinished);
    }

    [Fact]
    public void ANewRequest_ReplacesTheOneAnswered()
    {
        var writing = Shown.Request("read#1").Answered("read#1").Request("write#2");

        Assert.True(writing.Awaits("write#2"));
        Assert.False(writing.AnimationFinished().IsFinished);
        Assert.True(writing.AnimationFinished().Answered("write#2").IsFinished);
    }
}
