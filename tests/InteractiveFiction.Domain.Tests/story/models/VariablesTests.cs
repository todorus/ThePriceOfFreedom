using System.Text.RegularExpressions;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>
/// <c>content/stories/story/variables.ink</c>, a story's global variables, for stories to include next to
/// <c>functions.ink</c>: first every variable the game sets, the same in every story, then, below <see cref="Marker"/>,
/// the story's own.
/// </summary>
public sealed partial class VariablesTests
{
    private static readonly string Stories = Path.Combine(AppContext.BaseDirectory, "stories");
    private static readonly string Directory = Path.Combine(Stories, "story");
    private static readonly string Godot = Path.Combine(AppContext.BaseDirectory, "godot");
    private static readonly GameWorld World = new();

    /// <summary>Every variable the game sets in a story, by the feature that sets it.</summary>
    private static readonly IEnumerable<string> GameSets = MissionOutcome.Awaited;

    /// <summary>The line every copy has between the variables the game sets and the story's own.</summary>
    private const string Marker =
        "// ---- This story's own variables: set by the story, not the game; each story keeps its own below ----";

    [GeneratedRegex(@"^\s*VAR\s+(\w+)\s*=", RegexOptions.Multiline)]
    private static partial Regex Var();

    [GeneratedRegex(@"^\s*(?:VAR|LIST)\s+(\w+)\s*=", RegexOptions.Multiline)]
    private static partial Regex Global();

    private static IEnumerable<string> Declared() =>
        Var().Matches(Parts(Directory).Game).Select(match => match.Groups[1].Value);

    /// <summary>Every copy of the file: one per story folder, and the one beside the mission verification story.</summary>
    private static List<string> Folders() => System.IO.Directory.GetDirectories(Stories).Append(Godot).ToList();

    /// <summary>The copy in <paramref name="folder"/>, split at <see cref="Marker"/>, which it must have once.</summary>
    private static (string Game, string Own) Parts(string folder)
    {
        var text = File.ReadAllText(Path.Combine(folder, "variables.ink"));
        var parts = text.Split(Marker);
        Assert.True(parts.Length == 2, $"{folder}/variables.ink must have the marker line once: {Marker}");
        return (parts[0], parts[1]);
    }

    [Fact]
    public void Declares_ExactlyTheVariablesTheGameSets()
    {
        Assert.Equal(GameSets.Order(StringComparer.Ordinal), Declared().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryStory_AndTheMissionVerificationStory_HasTheSameGameVariables_BesideItsMainFile()
    {
        var expected = Parts(Directory).Game;
        var folders = Folders();

        Assert.NotEmpty(folders);
        Assert.All(folders, folder => Assert.Equal(expected, Parts(folder).Game));
    }

    [Fact]
    public void NoStory_DeclaresAVariableTheGameSets_AsItsOwn()
    {
        Assert.All(Folders(), folder =>
        {
            var own = Global().Matches(Parts(folder).Own).Select(match => match.Groups[1].Value);
            Assert.Empty(own.Intersect(GameSets));
        });
    }

    [Fact]
    public void TheCampaign_DeclaresDeliveryAndVisitState_WithoutPower()
    {
        Assert.Equal(
            [
                "delivery", "met_shepard_1", "tobias_dead", "met_heiress_2", "met_treasurer_2", "met_shepard_2",
                "met_heiress_3", "met_shepard_3", "met_treasurer_3", "met_heiress_4", "met_shepard_4", "met_treasurer_4",
                "heiress_has_module",
            ],
            Global().Matches(Parts(Directory).Own).Select(match => match.Groups[1].Value));
    }

    [Fact]
    public void EveryStory_AndTheMissionVerificationStory_IncludesIt()
    {
        var mains = System.IO.Directory.GetDirectories(Stories)
            .Select(folder => Path.Combine(folder, "story.ink"))
            .Append(Path.Combine(Godot, "mission_story.ink"))
            .ToList();

        Assert.All(mains, main => Assert.Contains("INCLUDE variables.ink", File.ReadAllText(main)));
    }

    [Fact]
    public void AStoryThatIncludesIt_CanBeGivenEveryVariableTheGameSets()
    {
        var runtime = new StoryRuntime("test", Json("""
            INCLUDE variables.ink
            {mission_deadline_met: In time.|Late.}
            """, Directory));

        Assert.Equal(false, runtime.Variable(MissionOutcome.DeadlineMet));
        foreach (var (name, value) in MissionOutcome.Variables(deadlineMet: true))
            runtime.SetVariable(name, value);

        Assert.Equal("In time.", runtime.ReadAll(World).Text());
    }

    [Theory]
    [InlineData(true, "Made it to High Garden, ride 1, on time.")]
    [InlineData(false, "Made it to High Garden, ride 1, late.")]
    public void TheMissionVerificationStory_GoesOnWithTheMissionsOutcome(bool deadlineMet, string line)
    {
        var json = File.ReadAllText(Path.Combine(Godot, "mission_story.ink.json"));
        var first = new StoryRuntime("mission", json);
        first.ReadAll(World);
        first.Choose(0);
        var resumed = new StoryRuntime("mission", json);
        resumed.RestoreState(first.SaveState());

        foreach (var (name, value) in MissionOutcome.Variables(deadlineMet))
            resumed.SetVariable(name, value);

        Assert.Equal(line, resumed.ReadAll(World).Text());
    }

    [Fact]
    public void TheMissionVerificationStory_MatchesItsSource()
    {
        Assert.Equal(
            Json(File.ReadAllText(Path.Combine(Godot, "mission_story.ink")), Godot),
            File.ReadAllText(Path.Combine(Godot, "mission_story.ink.json")));
    }
}
