using InteractiveFiction.Driving.Models;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.missions.models;

public sealed class MissionChoiceParserTests
{
    private static readonly MissionChoiceParser Parser = new();

    [Theory]
    [InlineData("MISSION: garage high_garden Deliver the package")]
    [InlineData("MISSION:garage high_garden Deliver the package")]
    [InlineData("  MISSION:   garage  high_garden   Deliver the package  ")]
    [InlineData("\tMISSION: garage high_garden Deliver the package\n")]
    public void Parse_ReadsTheStart_TheDestination_AndTheDescription(string text)
    {
        Assert.Equal(Mission("garage", "high_garden", "Deliver the package"), Parser.Parse(text));
    }

    [Fact]
    public void Parse_GivesNoTimeLimit_WithoutTheArgument()
    {
        Assert.Null(Assert.IsType<MissionChoice>(Parser.Parse("MISSION: garage high_garden Go")).TimeLimit);
    }

    [Theory]
    [InlineData("MISSION: garage high_garden Go time:1000", 1000)]
    [InlineData("MISSION:garage high_garden Go time:1000", 1000)]
    [InlineData("  MISSION:  garage high_garden  Go   time:90.5  ", 90.5)]
    [InlineData("MISSION: garage high_garden Go\ttime:0.25", 0.25)]
    [InlineData("MISSION: garage high_garden Go time:1e3", 1000)]
    public void Parse_ReadsTheTimeLimit_InSeconds(string text, double seconds)
    {
        Assert.Equal(
            Mission("garage", "high_garden", "Go") with { TimeLimit = TimeSpan.FromSeconds(seconds) },
            Parser.Parse(text));
    }

    [Fact]
    public void Parse_RunsTheJourneyToTheRight_WithoutTheArgument()
    {
        Assert.Equal(
            TravelDirection.Right,
            Assert.IsType<MissionChoice>(Parser.Parse("MISSION: garage high_garden Go")).Direction);
    }

    [Theory]
    [InlineData("MISSION: garage high_garden Go right:true", TravelDirection.Right)]
    [InlineData("MISSION: garage high_garden Go right:false", TravelDirection.Left)]
    [InlineData("MISSION: garage high_garden Go right:False", TravelDirection.Left)]
    [InlineData("MISSION: garage high_garden Go right:TRUE", TravelDirection.Right)]
    [InlineData("MISSION: garage high_garden Go right:false time:90", TravelDirection.Left)]
    public void Parse_ReadsWhetherTheJourneyRunsToTheRight(string text, TravelDirection direction)
    {
        Assert.Equal(direction, Assert.IsType<MissionChoice>(Parser.Parse(text)).Direction);
    }

    [Fact]
    public void Parse_ReadsTheDirection_BesideTheTimeLimit()
    {
        Assert.Equal(
            Mission("garage", "high_garden", "Go") with
            {
                TimeLimit = TimeSpan.FromSeconds(90),
                Direction = TravelDirection.Left,
            },
            Parser.Parse("MISSION: garage high_garden Go time:90 right:false"));
    }

    [Theory]
    [InlineData("Ask Kimi")]
    [InlineData("")]
    [InlineData("mission: garage high_garden Go")]
    [InlineData("Drive MISSION: garage high_garden Go")]
    [InlineData("MISSION garage high_garden Go")]
    [InlineData("CONVERSATION: high_garden Go")]
    public void Parse_GivesNull_ForTextInAnotherFormat(string text)
    {
        Assert.Null(Parser.Parse(text));
    }

    [Theory]
    [InlineData("MISSION: garage high_garden Go time:0", "time limit")]
    [InlineData("MISSION: garage high_garden Go time:-5", "time limit")]
    [InlineData("MISSION: garage high_garden Go time:abc", "time limit")]
    [InlineData("MISSION: garage high_garden Go time:NaN", "time limit")]
    [InlineData("MISSION: garage high_garden Go time:Infinity", "time limit")]
    [InlineData("MISSION: garage high_garden Go time:", "no value")]
    [InlineData("MISSION: garage high_garden Go tme:1000", "\"tme\"")]
    [InlineData("MISSION: garage high_garden Go Time:1000", "\"Time\"")]
    [InlineData("MISSION: garage high_garden Go time:1 time:2", "more than once")]
    [InlineData("MISSION: garage high_garden Go right:left", "not true or false")]
    [InlineData("MISSION: garage high_garden Go right:yes", "not true or false")]
    [InlineData("MISSION: garage high_garden Go right:0", "not true or false")]
    [InlineData("MISSION: garage high_garden Go right:", "no value")]
    [InlineData("MISSION: garage high_garden Go right:true right:false", "more than once")]
    [InlineData("MISSION: garage high_garden Go Right:false", "\"Right\"")]
    [InlineData("MISSION: garage high_garden", "no description")]
    [InlineData("MISSION: garage high_garden time:90", "no description")]
    [InlineData("MISSION: garage", "no destination")]
    [InlineData("MISSION:", "no start location")]
    [InlineData("MISSION: time:1000", "no start location")]
    [InlineData("MISSION: garage time:1000 Go", "no destination")]
    [InlineData("MISSION: garage garage Go", "starts where it ends")]
    public void Parse_GivesAMalformedChoice_WithTheReason_ForTextItCannotRead(string text, string reason)
    {
        var malformed = Assert.IsType<MalformedChoice>(Parser.Parse(text));

        Assert.Equal(text, malformed.Text);
        Assert.Contains(reason, malformed.Reason);
    }
}
