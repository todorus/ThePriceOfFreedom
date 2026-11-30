using System.Collections.Immutable;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Domain.Tests.story.models;

public sealed class ChoiceArgumentsTests
{
    private static readonly string[] Known = ["time", "rival", "cargo"];

    private static ChoiceArguments Read(string text) =>
        Assert.IsType<ChoiceArgumentsRead.Read>(ChoiceArguments.Parse(text, Known)).Arguments;

    private static string Failure(string text) =>
        Assert.IsType<ChoiceArgumentsRead.Failed>(ChoiceArguments.Parse(text, Known)).Reason;

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Parse_GivesNoArguments_ForEmptyText(string text)
    {
        Assert.Empty(Read(text).Values);
    }

    [Fact]
    public void Parse_ReadsOneArgument()
    {
        var arguments = Read("time:1000");

        Assert.True(arguments.TryGet("time", out var time));
        Assert.Equal("1000", time);
        Assert.False(arguments.TryGet("rival", out _));
    }

    [Theory]
    [InlineData("time:1000 rival:kimi cargo:data")]
    [InlineData("cargo:data time:1000 rival:kimi")]
    [InlineData("  rival:kimi\tcargo:data \n time:1000  ")]
    public void Parse_ReadsArguments_InAnyOrder(string text)
    {
        Assert.Equal(
            new Dictionary<string, string> { ["time"] = "1000", ["rival"] = "kimi", ["cargo"] = "data" }
                .OrderBy(pair => pair.Key),
            Read(text).Values.OrderBy(pair => pair.Key));
    }

    [Fact]
    public void Parse_ReadsAnyCombination_OfTheKnownArguments()
    {
        Assert.Equal(["cargo"], Read("cargo:data").Values.Keys);
        Assert.Equal(["rival", "time"], Read("time:5 rival:kimi").Values.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Parse_SplitsAtTheFirstColon_SoAValueMayHoldColons()
    {
        Assert.True(Read("cargo:a:b").TryGet("cargo", out var cargo));
        Assert.Equal("a:b", cargo);
    }

    [Fact]
    public void Parse_RejectsATokenWithoutAColon()
    {
        Assert.Contains("\"1000\"", Failure("time:5 1000"));
    }

    [Fact]
    public void Parse_RejectsAnEmptyName()
    {
        Assert.Contains("no name", Failure(":1000"));
    }

    [Fact]
    public void Parse_RejectsAnEmptyValue()
    {
        Assert.Contains("no value", Failure("time:"));
    }

    [Fact]
    public void Parse_RejectsAnArgumentGivenTwice()
    {
        Assert.Contains("more than once", Failure("time:1 rival:kimi time:2"));
    }

    [Theory]
    [InlineData("tme:1000", "\"tme\"")]
    [InlineData("TIME:1000", "\"TIME\"")]
    public void Parse_RejectsAnUnknownName_AndNamesTheKnownOnes(string text, string name)
    {
        var reason = Failure(text);

        Assert.Contains(name, reason);
        Assert.Contains("\"cargo\", \"rival\", \"time\"", reason);
    }

    [Fact]
    public void Parse_RejectsEveryArgument_WhenNoneAreKnown()
    {
        var reason = Assert.IsType<ChoiceArgumentsRead.Failed>(ChoiceArguments.Parse("time:1", [])).Reason;

        Assert.Contains("none", reason);
    }

    [Fact]
    public void Empty_HoldsNothing()
    {
        Assert.Equal(ImmutableDictionary<string, string>.Empty, ChoiceArguments.Empty.Values);
    }
}
