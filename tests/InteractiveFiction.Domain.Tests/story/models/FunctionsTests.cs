using System.Text.RegularExpressions;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary><c>content/stories/story/functions.ink</c>, which declares every function the game binds, for stories to include.</summary>
public sealed partial class FunctionsTests
{
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "stories", "story");

    [GeneratedRegex(@"^\s*EXTERNAL\s+(\w+)\s*\(", RegexOptions.Multiline)]
    private static partial Regex External();

    private static IEnumerable<string> Declared() =>
        External().Matches(File.ReadAllText(Path.Combine(Directory, "functions.ink")))
            .Select(match => match.Groups[1].Value);

    [GeneratedRegex(@"^\s*(?:EXTERNAL|===\s*function)\s+(\w+)\s*\(([^)]*)\)", RegexOptions.Multiline)]
    private static partial Regex Signature();

    /// <summary>Each external, or each ink function, as its name and how many parameters it takes.</summary>
    private static IEnumerable<string> Signatures(string kind) =>
        Signature().Matches(File.ReadAllText(Path.Combine(Directory, "functions.ink")))
            .Where(match => match.Value.TrimStart().StartsWith(kind, StringComparison.Ordinal))
            .Select(match => $"{match.Groups[1].Value}/{match.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Length}");

    [Fact]
    public void EveryExternal_HasAFallbackForInky_WithTheSameParameters()
    {
        Assert.Equal(Signatures("EXTERNAL").Order(StringComparer.Ordinal), Signatures("===").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Declares_ExactlyTheFunctionsTheIntegrationsBind()
    {
        var day = Day("morning");
        var runtime = Runtime("Hi.");
        IStoryIntegration[] all =
        [
            new ItemStoryIntegration(),
            new CharacterStoryIntegration(day),
            new LocationStoryIntegration(),
            new TimeStoryIntegration(),
            new ClockStoryIntegration(day),
            new StageStoryIntegration(),
        ];
        foreach (var integration in all)
            integration.Register(runtime);

        Assert.Equal(runtime.Bound.Order(StringComparer.Ordinal), Declared().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryStory_HasTheSameCopy_BesideItsMainFile()
    {
        var stories = System.IO.Directory.GetDirectories(Path.Combine(AppContext.BaseDirectory, "stories"));
        var expected = File.ReadAllText(Path.Combine(Directory, "functions.ink"));

        Assert.NotEmpty(stories);
        Assert.All(stories, story => Assert.Equal(expected, File.ReadAllText(Path.Combine(story, "functions.ink"))));
    }

    [Fact]
    public void AStoryThatIncludesIt_CompilesAndCallsOnlyWhatItUses()
    {
        var runtime = new StoryRuntime("test", Json("""
            INCLUDE functions.ink
            {location_name("tavern")}
            """, Directory));

        Assert.Equal(["location_name"], runtime.Externals);
    }
}
