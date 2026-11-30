using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Domain.Tests.voice.models;

public sealed class BarkIntegrationReportTests
{
    private static readonly CharacterId Shepard = new("shepard");
    private static readonly CharacterId Courier = new("courier");

    private static RegisteredBark Bark(string id, string path, params bool[] clips) =>
        new(id, path, clips.Select((exists, index) => new BarkClip($"{path}/{index + 1}.wav", exists)).ToImmutableList(), 0);

    private static BarkIntegrationReport Report(string story, params CharacterBarks[] characters)
    {
        var catalog = new BarkCatalog([.. characters]);
        var script = VoiceScript.Read(InkSourceScanner.Scan("story.ink", _ => story, []), catalog.Ids);
        return BarkIntegrationReport.Build(script, catalog);
    }

    private static BarkIntegrationRow Row(BarkIntegrationReport report, CharacterId character, string id) =>
        Assert.Single(report.Rows, row => row.Character == character && row.BarkId == id);

    [Fact]
    public void ABark_WithOwnRecordings_IsOk()
    {
        var report = Report("SHEPARD: \"Bye.\" #bark: bye-2\nSHEPARD: \"Bye.\" #bark: bye",
            new CharacterBarks(Shepard, "Shepard", [Bark("bye", "shepard/bye", true, true)]));

        var row = Row(report, Shepard, "bye");
        Assert.Equal(BarkStatus.Ok, row.Status);
        Assert.Equal(["story.ink:1", "story.ink:2"], row.UsedOn);
        Assert.Equal("random, 2", row.RequestedText);
        Assert.Equal(2, row.Variations);
        Assert.True(row.HasVariations);
        Assert.Equal("", row.Details);
    }

    [Fact]
    public void ABark_TheSpeakerDoesNotHave_IsMissing()
    {
        var report = Report("SHEPARD: \"Bye.\" #bark: farewell-2",
            new CharacterBarks(Shepard, "Shepard", []));

        var row = Row(report, Shepard, "farewell");
        Assert.Equal(BarkStatus.MissingBark, row.Status);
        Assert.Null(row.Bark);
        Assert.Contains("Shepard (shepard)", row.Details);
    }

    [Fact]
    public void ARecording_WhoseFileIsGone_IsAMissingFile()
    {
        var report = Report("SHEPARD: \"Bye.\" #bark: bye",
            new CharacterBarks(Shepard, "Shepard", [Bark("bye", "shepard/bye", true, false)]));

        var row = Row(report, Shepard, "bye");
        Assert.Equal(BarkStatus.MissingFile, row.Status);
        Assert.Equal(1, row.Variations);
        Assert.Contains("shepard/bye/2.wav", row.Details);
    }

    [Fact]
    public void ABark_WithoutRecordings_IsAMissingFile()
    {
        var report = Report("SHEPARD: \"Bye.\" #bark: bye",
            new CharacterBarks(Shepard, "Shepard", [new RegisteredBark("bye", "shepard/bye", [], 2)]));

        var row = Row(report, Shepard, "bye");
        Assert.Equal(BarkStatus.MissingFile, row.Status);
        Assert.Contains("2 empty clip slots", row.Details);
    }

    [Theory]
    [InlineData("bye-3")]
    [InlineData("bye-0")]
    public void AVariation_TheBarkDoesNotHave_IsMissing(string tag)
    {
        var report = Report($"SHEPARD: \"Bye.\" #bark: {tag}",
            new CharacterBarks(Shepard, "Shepard", [Bark("bye", "shepard/bye", true, true)]));

        Assert.Equal(BarkStatus.MissingVariation, Row(report, Shepard, "bye").Status);
    }

    [Fact]
    public void ADynamicTag_IsReportedAsWritten()
    {
        var report = Report("COURIER: \"Hi.\" #bark: hi-{greet}",
            new CharacterBarks(Courier, "Courier", [Bark("hi", "shared/hi", true)]));

        Assert.Equal(BarkStatus.Dynamic, Row(report, Courier, "hi-{greet}").Status);
        Assert.Equal(BarkStatus.Unused, Row(report, Courier, "hi").Status);
    }

    [Fact]
    public void RecordingsSharedWithOthers_AreShared()
    {
        var hi = Bark("hi", "shared/hi", true, true);
        var report = Report("COURIER: \"Hi.\" #bark: hi",
            new CharacterBarks(Courier, "Courier", [hi]),
            new CharacterBarks(Shepard, "Shepard", [hi]));

        var row = Row(report, Courier, "hi");
        Assert.Equal(BarkStatus.Shared, row.Status);
        Assert.Equal([Shepard], row.SharedWith);
        Assert.Equal("shared/hi (shared with 1)", row.SourceText);
        Assert.Equal(BarkStatus.Unused, Row(report, Shepard, "hi").Status);
    }

    [Fact]
    public void TheWorstProblem_Wins_AndEveryProblemIsListed()
    {
        var bye = Bark("bye", "shared/bye", true, false);
        var report = Report("COURIER: \"Bye.\" #bark: bye-5",
            new CharacterBarks(Courier, "Courier", [bye]),
            new CharacterBarks(Shepard, "Shepard", [bye]));

        var row = Row(report, Courier, "bye");
        Assert.Equal(BarkStatus.MissingFile, row.Status);
        Assert.Contains("Missing file", row.Details);
        Assert.Contains("variation 5", row.Details);
        Assert.Contains("Shared with 1 other character.", row.Details);
    }

    [Fact]
    public void TheId_IsMatchedAsInTheGame_AnExactMatchWinning()
    {
        var lower = Bark("bye", "own/bye", true);
        var upper = Bark("Bye", "own/Bye", true);
        var report = Report("SHEPARD: \"Bye.\" #bark: BYE\nSHEPARD: \"Bye.\" #bark: Bye",
            new CharacterBarks(Shepard, "Shepard", [lower, upper]));

        Assert.Equal(["story.ink:1"], Row(report, Shepard, "bye").UsedOn);
        Assert.Equal(["story.ink:2"], Row(report, Shepard, "Bye").UsedOn);
    }

    [Fact]
    public void ABark_ShadowedByAnEarlierOne_SaysSo()
    {
        var report = Report("",
            new CharacterBarks(Shepard, "Shepard", [Bark("bye", "own/bye", true), Bark("bye", "shared/bye", true)]));

        var rows = report.Rows.Where(row => row.BarkId == "bye").ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal("", rows.Single(row => row.Bark!.ResourcePath == "own/bye").Details);
        Assert.Contains("earlier bark", rows.Single(row => row.Bark!.ResourcePath == "shared/bye").Details);
    }

    [Fact]
    public void Rows_AreByCharacter_ThenWorstFirst()
    {
        var report = Report("SHEPARD: \"Hi.\" #bark: hi\nSHEPARD: \"No.\" #bark: no\nCOURIER: \"Hey.\" #bark: hey",
            new CharacterBarks(Shepard, "Shepard", [Bark("hi", "own/hi", true), Bark("unused", "own/unused", true)]),
            new CharacterBarks(Courier, "Courier", []));

        Assert.Equal(
            ["shepard no", "shepard hi", "shepard unused", "courier hey"],
            report.Rows.Select(row => $"{row.Character.Value} {row.BarkId}"));
        Assert.Contains((BarkStatus.MissingBark, 2), report.Summary);
        Assert.Contains((BarkStatus.Ok, 1), report.Summary);
        Assert.Contains((BarkStatus.Unused, 1), report.Summary);
    }

    [Fact]
    public void TheCsv_HasARowPerBark_AndCanLeaveUnusedOut()
    {
        var report = Report("SHEPARD: \"Bye.\" #bark: bye-2",
            new CharacterBarks(Shepard, "Shepard",
                [Bark("bye", "own/bye", true, true), Bark("hi", "own/hi", true)]));

        Assert.Equal(
            "Character,Bark Id,Status,Used On,Lines,Requested,Variations,Has Variations,Source,Details\r\n" +
            "Shepard (shepard),bye,OK,1,story.ink:1,2,2,Yes,own/bye,\r\n" +
            "Shepard (shepard),hi,Unused,0,,,1,No,own/hi,\r\n",
            report.ToCsv());
        Assert.DoesNotContain("Unused", report.ToCsv(includeUnused: false));
    }
}
