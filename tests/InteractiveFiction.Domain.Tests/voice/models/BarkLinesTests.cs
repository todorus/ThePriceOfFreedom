using InteractiveFiction.Characters.Models;
using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Domain.Tests.voice.models;

public sealed class BarkLinesTests
{
    private static readonly CharacterId Shepard = new("shepard");
    private static readonly CharacterId Courier = new("courier");
    private static readonly CharacterId[] Characters = [Shepard, Courier];

    private static VoiceScript Read(string story) =>
        VoiceScript.Read(InkSourceScanner.Scan("story.ink", _ => story, []), Characters);

    [Fact]
    public void ABarkedLine_GivesItsRole_TagAndSpeech()
    {
        var script = Read("""
            === knot ===
            #bark: bye-2
            SHEPARD: The Shepard smiles. "Off you go." He waves. "Now."
            """);

        var line = Assert.Single(script.Lines);
        Assert.Equal(Shepard, line.Role);
        Assert.Equal("bye-2", line.Tag);
        Assert.Equal("bye", line.BarkId);
        Assert.Equal(2, line.Variation);
        Assert.False(line.IsDynamic);
        Assert.Equal("Off you go. Now.", line.Line);
        Assert.Equal("story.ink:3", line.Source);
        Assert.Empty(script.Warnings);
    }

    [Fact]
    public void ALine_WithoutQuotes_IsItsWholeText()
    {
        var line = Assert.Single(Read("COURIER: sighs. #bark: no").Lines);

        Assert.Equal("sighs.", line.Line);
        Assert.Null(line.Variation);
    }

    [Fact]
    public void CurlyQuotes_AreSpeechToo()
    {
        Assert.Equal("Hi.", Assert.Single(Read("COURIER: “Hi.” #bark: hi").Lines).Line);
    }

    [Fact]
    public void UntaggedLines_AreNotBarked()
    {
        Assert.Empty(Read("SHEPARD: \"Hello.\"\n#mood: calm\nCOURIER: \"Hi.\"").Lines);
    }

    [Fact]
    public void TheContext_IsTheParagraphBefore_ItAndTheOneAfter()
    {
        var script = Read("""
            === knot ===
            The door opens.
            SHEPARD: "Hello." #bark: hello
            + [Continue]
            -
            COURIER: "Hi."
            """);

        Assert.Equal(
            "The door opens.\n\n" + BarkLines.LinePrefix + "SHEPARD: \"Hello.\"\n\nCOURIER: \"Hi.\"",
            Assert.Single(script.Lines).Context);
    }

    [Fact]
    public void TheContext_StopsAtTheKnot()
    {
        var script = Read("""
            === one ===
            Elsewhere.
            === two ===
            SHEPARD: "Hello." #bark: hello
            === three ===
            Later.
            """);

        Assert.Equal(BarkLines.LinePrefix + "SHEPARD: \"Hello.\"", Assert.Single(script.Lines).Context);
    }

    [Fact]
    public void DynamicTags_AreKeptAsWritten()
    {
        var script = Read("""
            #bark: hi-{greet}
            COURIER: "Hi."
            #bark: {greeting}
            COURIER: "Hey."
            """);

        Assert.All(script.Lines, line =>
        {
            Assert.True(line.IsDynamic);
            Assert.Null(line.Variation);
            Assert.Equal(line.Tag, line.BarkId);
        });
        Assert.Equal(["hi-{greet}", "{greeting}"], script.Lines.Select(line => line.Tag));
    }

    [Fact]
    public void ABarkOnNarration_IsAWarning_NotALine()
    {
        var script = Read("The wind howls. #bark: bye");

        Assert.Empty(script.Lines);
        Assert.StartsWith("story.ink:1: ", Assert.Single(script.Warnings));
    }

    [Fact]
    public void AnUnknownSpeaker_IsAWarning()
    {
        var script = Read("COURRIER: \"Bye.\" #bark: bye");

        Assert.Empty(script.Lines);
        Assert.Contains(script.Warnings, warning => warning.Contains("COURRIER"));
    }

    [Fact]
    public void SeveralBarks_BarkTheFirst_AndWarn()
    {
        var script = Read("SHEPARD: \"Bye.\" #bark: bye #bark: hello");

        Assert.Equal("bye", Assert.Single(script.Lines).Tag);
        Assert.Single(script.Warnings);
    }

    [Fact]
    public void TheSpeaker_IsMatchedInAnyCapitalisation()
    {
        Assert.Equal(Shepard, Assert.Single(Read("Shepard: \"Bye.\" #bark: bye").Lines).Role);
    }

    [Fact]
    public void Roles_AreEveryoneWhoBarks_ByIdWithTheirLinesInOrder()
    {
        var script = Read("""
            SHEPARD: "One." #bark: a
            COURIER: "Two." #bark: b
            SHEPARD: "Three." #bark: c
            """);

        Assert.Equal([Courier, Shepard], script.Roles);
        Assert.Equal(["a", "c"], script.LinesOf(Shepard).Select(line => line.Tag));
    }

    [Fact]
    public void ARolesSheet_HasTheBarkIdLineAndContext()
    {
        var script = Read("""
            Before.
            SHEPARD: "Hi, you." #bark: hi-2
            """);

        Assert.Equal(
            "Bark Id,Line,Context\r\n" +
            "hi-2,\"Hi, you.\",\"Before.\n\n> SHEPARD: \"\"Hi, you.\"\"\"\r\n",
            script.CsvFor(Shepard));
        Assert.Equal("shepard.csv", VoiceScript.FileNameFor(Shepard));
    }
}
