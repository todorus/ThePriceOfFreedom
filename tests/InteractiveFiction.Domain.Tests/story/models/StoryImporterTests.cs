using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>Stories a writer imports from the start menu to test them.</summary>
public sealed class StoryImporterTests
{
    private static readonly string JsonPath = Path.Combine(AppContext.BaseDirectory, "stories", "mission_test", "story.ink.json");

    [Fact]
    public void Import_AnExportedStory_KeepsItsIdAndJson()
    {
        var json = File.ReadAllText(JsonPath);

        var result = StoryImporter.Import("import:story.ink.json", json);

        var imported = Assert.IsType<StoryImportSucceeded>(result);
        Assert.Equal("import:story.ink.json", imported.Story.Id);
        Assert.Equal(json, imported.Story.Json);
    }

    [Fact]
    public void Import_AStoryWithAByteOrderMark_Succeeds()
    {
        var json = "\uFEFF" + File.ReadAllText(JsonPath);

        Assert.IsType<StoryImportSucceeded>(StoryImporter.Import("import:bom.ink.json", json));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\t")]
    [InlineData("\uFEFF")]
    public void Import_NoText_FailsWithAReason(string json)
    {
        var failed = Assert.IsType<StoryImportFailed>(StoryImporter.Import("import:empty.ink.json", json));

        Assert.Contains("import:empty.ink.json", failed.Reason);
        Assert.Contains("empty", failed.Reason);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"inkVersion\": 21, \"root\": ")]
    [InlineData("not json at all")]
    public void Import_SomethingThatIsNotInk_FailsWithTheLoadMessage(string json)
    {
        var failed = Assert.IsType<StoryImportFailed>(StoryImporter.Import("import:broken.ink.json", json));

        Assert.StartsWith("Story \"import:broken.ink.json\" could not be loaded:", failed.Reason);
    }

    [Fact]
    public void Import_WithoutAnId_Throws()
    {
        Assert.Throws<ArgumentException>(() => StoryImporter.Import("", "{}"));
    }

    [Theory]
    [InlineData("/home/writer/stories/meeting.ink.json", "import:meeting.ink.json")]
    [InlineData(@"C:\Users\writer\meeting.ink.json", "import:meeting.ink.json")]
    [InlineData("res://content/stories/mission_test/story.ink.json", "import:story.ink.json")]
    [InlineData("meeting.ink.json", "import:meeting.ink.json")]
    public void IdFor_IsTheFileName(string path, string id)
    {
        Assert.Equal(id, StoryImporter.IdFor(path));
    }

    [Fact]
    public void Telemetry_WritesAnImportedStoryAsItsIdOnly()
    {
        var story = new ImportedStory("import:story.ink.json", File.ReadAllText(JsonPath));

        Assert.Equal("{\"Story\":\"import:story.ink.json\"}", new CarriesStory(story).ToJson());
    }

    private sealed record CarriesStory(ImportedStory Story) : IDomainEvent;
}
