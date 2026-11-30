using System.Collections.Immutable;
using System.Text.Json.Nodes;
using InteractiveFiction.SaveGames.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.savegame.models;

public sealed class SaveGameOperationTests
{
    private static readonly SaveGame Save =
        new(new SuspendedStory("story", 3, "{}"), ImmutableDictionary<string, JsonObject>.Empty);

    private static IEnumerable<SaveGameStep> Steps(SaveGameOperation operation)
    {
        while (true)
        {
            yield return operation.Step;
            if (operation.IsDone)
                yield break;
            operation = operation.Next();
        }
    }

    [Fact]
    public void Continue_ResetsTheWorld_LoadsTheSave_ThenHandsOverTheStory() =>
        Assert.Equal(
            [SaveGameStep.ResettingWorld, SaveGameStep.LoadingWorld, SaveGameStep.StoringStory, SaveGameStep.Done],
            Steps(SaveGameOperation.Continue("c", Save)));

    [Fact]
    public void NewGame_ResetsTheWorld_ThenDropsAnySuspendedStory() =>
        Assert.Equal(
            [SaveGameStep.ResettingWorld, SaveGameStep.DroppingStory, SaveGameStep.Done],
            Steps(SaveGameOperation.NewGame("n")));

    [Fact]
    public void EachStep_AwaitsItsOwnAnswer_AndIgnoresOthers()
    {
        var resetting = SaveGameOperation.Continue("c", Save);
        var loading = resetting.Next();

        Assert.True(resetting.Awaits("c#reset"));
        Assert.False(resetting.Awaits("c"));
        Assert.False(resetting.Awaits(null));
        Assert.False(loading.Awaits("c#reset"));
        Assert.True(loading.Awaits("c#load"));
        Assert.True(loading.Next().Awaits("c#story"));
        Assert.True(SaveGameOperation.NewGame("n").Next().Awaits("n#drop"));
    }

    [Fact]
    public void ADoneOperation_AwaitsNothing_AndGoesNoFurther()
    {
        var done = SaveGameOperation.NewGame("n").Next().Next();

        Assert.Null(done.AwaitedRequest);
        Assert.False(done.Awaits("n#drop"));
        Assert.Throws<InvalidOperationException>(() => done.Next());
    }

    [Fact]
    public void AnOperation_NeedsARequestId() =>
        Assert.Throws<ArgumentException>(() => SaveGameOperation.NewGame(""));
}
