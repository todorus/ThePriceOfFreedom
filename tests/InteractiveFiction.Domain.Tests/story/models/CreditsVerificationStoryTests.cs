using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>The story <c>tests/godot/credits-verification.tscn</c> plays: its export, and that it ends after one line.</summary>
public sealed class CreditsVerificationStoryTests
{
    private static readonly string Godot = Path.Combine(AppContext.BaseDirectory, "godot");

    private static string Export => File.ReadAllText(Path.Combine(Godot, "credits_story.ink.json"));

    [Fact]
    public void It_matches_its_source()
    {
        Assert.Equal(Json(File.ReadAllText(Path.Combine(Godot, "credits_story.ink")), Godot), Export);
    }

    [Fact]
    public void It_ends_after_its_line()
    {
        var story = new StoryRuntime("credits", Export);

        Assert.Equal("The last delivery is made. The city lights go out one by one.", story.ReadAll(new GameWorld()).Text());
        Assert.True(story.HasEnded);
    }
}
