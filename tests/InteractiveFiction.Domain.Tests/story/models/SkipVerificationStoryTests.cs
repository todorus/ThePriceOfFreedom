using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>The story <c>tests/godot/skip-verification.tscn</c> plays: its export, and the path the skip takes.</summary>
public sealed class SkipVerificationStoryTests
{
    private static readonly string Godot = Path.Combine(AppContext.BaseDirectory, "godot");
    private static readonly GameWorld World = new();

    private static string Export => File.ReadAllText(Path.Combine(Godot, "skip_story.ink.json"));

    [Fact]
    public void It_matches_its_source()
    {
        Assert.Equal(Json(File.ReadAllText(Path.Combine(Godot, "skip_story.ink")), Godot), Export);
    }

    [Fact]
    public void It_includes_the_variables_the_game_sets()
    {
        Assert.Contains("INCLUDE variables.ink", File.ReadAllText(Path.Combine(Godot, "skip_story.ink")));
    }

    [Fact]
    public void The_first_choice_leads_on_to_the_mission()
    {
        var story = new StoryRuntime("skip", Export);
        var opening = story.ReadAll(World);
        Assert.Equal(3, opening.Count(read => read.Text.Length > 0));

        story.Choose(0);
        var inside = story.ReadAll(World).Text();

        Assert.StartsWith("You step inside, out of the rain.", inside);
        Assert.DoesNotContain("The skip never reads this line.", inside);
        Assert.EndsWith("\"High Garden. Before the shift changes, or the buyer walks.\"", inside);
    }

    [Theory]
    [InlineData(true, "Made it to High Garden, on time.")]
    [InlineData(false, "Made it to High Garden, late.")]
    public void After_the_mission_it_goes_on_with_the_outcome(bool deadlineMet, string line)
    {
        var story = new StoryRuntime("skip", Export);
        story.ReadAll(World);
        story.Choose(0);
        story.ReadAll(World);
        story.Choose(0);
        foreach (var (name, value) in MissionOutcome.Variables(deadlineMet))
            story.SetVariable(name, value);

        Assert.Equal(line, story.ReadAll(World).Text());
    }
}
