using System.Collections.Immutable;
using System.Text.Json.Nodes;
using InteractiveFiction.SaveGames.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.savegame.models;

public sealed class SaveGameFormatTests
{
    private static readonly SaveGame Save = new(
        new SuspendedStory("res://story.json", 12, """{"inkSaveVersion":10,"flows":{"x":1.0}}"""),
        ImmutableDictionary<string, JsonObject>.Empty
            .Add("time", new JsonObject { ["now"] = 3 })
            .Add("characters", new JsonObject { ["courier"] = new JsonObject { ["location"] = "garage", ["movedAt"] = null } }));

    private static SaveGame Loaded(string text) => Assert.IsType<SaveGameRead.Loaded>(SaveGameFormat.Read(text)).Save;

    [Fact]
    public void Read_GivesBackWhatWriteWrote_InkStateExactly()
    {
        var read = Loaded(SaveGameFormat.Write(Save));

        Assert.Equal(Save.Story, read.Story);
        Assert.Equal(["characters", "time"], read.World.Keys.Order());
        Assert.Equal(Save.World["time"].ToJsonString(), read.World["time"].ToJsonString());
        Assert.Equal(Save.World["characters"].ToJsonString(), read.World["characters"].ToJsonString());
    }

    [Fact]
    public void Write_LeavesTheSaveGameAsItWas_SoItCanBeWrittenAgain()
    {
        var once = SaveGameFormat.Write(Save);

        Assert.Equal(once, SaveGameFormat.Write(Save));
    }

    [Fact]
    public void Write_KeepsNothingTheStoryAwaits_SinceASaveIsTakenAtChoices()
    {
        var text = SaveGameFormat.Write(Save);

        Assert.DoesNotContain("Awaiting", text);
        Assert.Contains("\"version\": 1", text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"version":2,"story":{"id":"s","turn":1,"state":"{}"}}""")]
    [InlineData("""{"story":{"id":"s","turn":1,"state":"{}"}}""")]
    [InlineData("""{"version":1,"story":{"id":"","turn":1,"state":"{}"}}""")]
    [InlineData("""{"version":1,"story":{"id":"s","turn":-1,"state":"{}"}}""")]
    [InlineData("""{"version":1,"story":{"id":"s","turn":"1","state":"{}"}}""")]
    [InlineData("""{"version":1,"story":{"id":"s","turn":1}}""")]
    [InlineData("""{"version":1,"story":{"id":"s","turn":1,"state":"{}"},"world":[]}""")]
    [InlineData("""{"version":1,"story":{"id":"s","turn":1,"state":"{}"},"world":{"time":3}}""")]
    public void Read_SomethingThatIsNotASaveGame_SaysWhy(string text) =>
        Assert.False(string.IsNullOrEmpty(Assert.IsType<SaveGameRead.Unreadable>(SaveGameFormat.Read(text)).Reason));

    [Fact]
    public void Read_ASaveWithoutAWorld_HasNoSections() =>
        Assert.Empty(Loaded("""{"version":1,"story":{"id":"s","turn":1,"state":"{}"}}""").World);
}
