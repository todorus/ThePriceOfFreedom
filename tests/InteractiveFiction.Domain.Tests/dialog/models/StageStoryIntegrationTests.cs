using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class StageStoryIntegrationTests
{
    private const string Externals = """
        EXTERNAL enter_stage(character)
        EXTERNAL exit_stage(character)
        EXTERNAL clear_stage()

        """;

    private static readonly GameWorld Cafe = WorldOf(Day("morning"), Places("cafe"), Character("claire", "cafe"));

    private static StoryRead Read(string source)
    {
        var runtime = Runtime(Externals + source);
        new StageStoryIntegration().Register(runtime);
        return runtime.Read(Cafe, revision: 0);
    }

    [Fact]
    public void ClearStage_GivesTheDirection_WithoutChangingTheWorld()
    {
        var read = Read("""
            ~ clear_stage()
            The room empties.
            """);

        Assert.Equal([new ClearStage()], read.Directions);
        Assert.False(read.Transaction.HasChanges);
    }

    [Fact]
    public void ExitStage_GivesTheDirection_ForTheCharacter()
    {
        var read = Read("""
            ~ exit_stage("claire")
            Claire walks out.
            """);

        Assert.Equal([new ExitStage(Who("claire"))], read.Directions);
        Assert.Equal("exit_stage(\"claire\")", read.Directions[0].ToString());
    }

    [Fact]
    public void EnterStage_GivesTheDirection_ForTheCharacter()
    {
        var read = Read("""
            ~ enter_stage("claire")
            Claire is already at the counter.
            """);

        Assert.Equal([new EnterStage(Who("claire"))], read.Directions);
        Assert.Equal("enter_stage(\"claire\")", read.Directions[0].ToString());
        Assert.False(read.Transaction.HasChanges);
    }

    [Fact]
    public void EnterStage_OfAnUnknownCharacter_FailsTheRead()
    {
        var exception = Assert.Throws<StoryReadException>(() => Read("""
            ~ enter_stage("clare")
            Someone walks in.
            """));

        Assert.IsType<UnknownWorldIdException>(exception.InnerException);
    }

    [Fact]
    public void ExitStage_OfAnUnknownCharacter_FailsTheRead()
    {
        var exception = Assert.Throws<StoryReadException>(() => Read("""
            ~ exit_stage("clare")
            Someone walks out.
            """));

        Assert.IsType<UnknownWorldIdException>(exception.InnerException);
    }
}
