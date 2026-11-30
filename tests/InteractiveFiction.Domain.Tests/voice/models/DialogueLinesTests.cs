using InteractiveFiction.Characters.Models;
using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Domain.Tests.voice.models;

public sealed class DialogueLinesTests
{
    private static readonly CharacterId Heiress = new("heiress");
    private static readonly CharacterId Courier = new("courier");

    private static InkParagraph Paragraph(string text, int line = 1, string knot = "meeting", string stitch = "") =>
        new("chapter/heiress.ink", line, knot, text, [], stitch);

    private static DialogueScript Read(params InkParagraph[] paragraphs) =>
        DialogueScript.Read(new InkScan([.. paragraphs], []), [Heiress, Courier]);

    [Fact]
    public void EachQuote_IsALine_WithTheWholeParagraph()
    {
        const string text = "HEIRESS: The girl pauses. \"Oh, it's you. Hello.\" She hops off. \"I need you.\"";
        var script = Read(Paragraph(text, 12, "two_heiress"));

        Assert.Equal(
        [
            new DialogueLine(Heiress, "two_heiress", "chapter/heiress.ink:12", "Oh, it's you. Hello.", text),
            new DialogueLine(Heiress, "two_heiress", "chapter/heiress.ink:12", "I need you.", text),
        ], script.Lines);
    }

    [Fact]
    public void ALineInAStitch_IsLocatedByKnotAndStitch()
    {
        var line = Assert.Single(Read(Paragraph("COURIER: \"Bye.\"", stitch: "later")).Lines);

        Assert.Equal("meeting.later", line.Location);
    }

    [Fact]
    public void CurlyQuotes_AreLines()
    {
        var line = Assert.Single(Read(Paragraph("HEIRESS: “Don't be rude,” she hisses.")).Lines);

        Assert.Equal("Don't be rude,", line.Line);
    }

    [Fact]
    public void TheSpeaker_IsMatchedInAnyCase()
    {
        var line = Assert.Single(Read(Paragraph("Heiress: \"Shoo.\"")).Lines);

        Assert.Equal(Heiress, line.Role);
    }

    [Theory]
    [InlineData("HEIRESS: The girl sticks out her tongue.")]
    [InlineData("COURIER: 'I can see why,' Red thinks.")]
    [InlineData("REPORTER: \"Breaking news.\"")]
    [InlineData("\"Follow me,\" Linda says.")]
    [InlineData("HEIRESS: \"\" she says.")]
    public void WhatNoWantedRoleSaysOutLoud_IsNoLine(string text)
    {
        Assert.Empty(Read(Paragraph(text)).Lines);
    }

    [Fact]
    public void InkLogicInAQuote_StaysAsWritten()
    {
        var line = Assert.Single(Read(Paragraph("COURIER: \"{Hi|Hello} again.\"")).Lines);

        Assert.Equal("{Hi|Hello} again.", line.Line);
    }

    [Fact]
    public void ARolesSheet_HoldsItsLines_InStoryOrder()
    {
        var script = Read(
            Paragraph("HEIRESS: \"First, then.\"", 1),
            Paragraph("COURIER: \"Not mine.\"", 2),
            Paragraph("HEIRESS: She says \"Second.\"", 3));

        Assert.Equal(
            "Location,Source,Line,Paragraph\r\n" +
            "meeting,chapter/heiress.ink:1,\"First, then.\",\"HEIRESS: \"\"First, then.\"\"\"\r\n" +
            "meeting,chapter/heiress.ink:3,Second.,\"HEIRESS: She says \"\"Second.\"\"\"\r\n",
            script.CsvFor(Heiress));
    }

    [Fact]
    public void ARoleWithoutLines_HasAnEmptySheet()
    {
        var script = Read(Paragraph("COURIER: \"Hi.\""));

        Assert.Equal([Heiress, Courier], script.Roles);
        Assert.Equal("Location,Source,Line,Paragraph\r\n", script.CsvFor(Heiress));
        Assert.Equal("heiress.csv", DialogueScript.FileNameFor(Heiress));
    }

    [Fact]
    public void ByDefault_ThePrincipalsAreRead()
    {
        var script = DialogueScript.Read(new InkScan([Paragraph("FATHER: \"Hhhgg.\"")], ["A warning."]));

        Assert.Equal(DialogueScript.Principals, script.Roles);
        Assert.Equal(
            ["mechanic", "courier", "heiress", "father", "treasurer", "shepard"],
            DialogueScript.Principals.Select(role => role.Value));
        Assert.Equal(new CharacterId("father"), Assert.Single(script.Lines).Role);
        Assert.Equal(["A warning."], script.Warnings);
    }
}
