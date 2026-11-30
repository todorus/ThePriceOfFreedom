using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Domain.Tests.voice.models;

public sealed class InkSourceScannerTests
{
    private static InkScan Scan(string root, IReadOnlyDictionary<string, string>? includes = null,
        params string[] excluded)
    {
        var files = new Dictionary<string, string>(includes ?? new Dictionary<string, string>())
        {
            ["stories/story.ink"] = root,
        };
        return InkSourceScanner.Scan("stories/story.ink", path => files.GetValueOrDefault(path), excluded);
    }

    private static string[] Texts(InkScan scan) => scan.Paragraphs.Select(paragraph => paragraph.Text).ToArray();

    [Fact]
    public void TextLines_AreParagraphs_WithTheirFileLineAndKnot()
    {
        var scan = Scan("""
            Before any knot.
            === meeting ===
            SHEPARD: "Hello."
            = later
            COURIER: "Bye."
            """);

        Assert.Equal(
        [
            new InkParagraph("story.ink", 1, "", "Before any knot.", []),
            new InkParagraph("story.ink", 3, "meeting", "SHEPARD: \"Hello.\"", []),
            new InkParagraph("story.ink", 5, "meeting", "COURIER: \"Bye.\"", [], "later"),
        ], scan.Paragraphs);
        Assert.Empty(scan.Warnings);
    }

    [Fact]
    public void Stitches_AreInTheLocation_UntilTheNextKnot()
    {
        var scan = Scan("""
            === meeting ===
            Before the stitch.
            = later
            In the stitch.
            =later_still
            In the next stitch.
            === parting ===
            In the next knot.
            === function greet() ===
            ~ return
            """);

        Assert.Equal(
            ["meeting", "meeting.later", "meeting.later_still", "parting"],
            scan.Paragraphs.Select(paragraph => paragraph.Location));
        Assert.Equal(["", "later", "later_still", ""], scan.Paragraphs.Select(paragraph => paragraph.Stitch));
    }

    [Fact]
    public void WhatIsNotPrinted_IsNoParagraph()
    {
        var scan = Scan("""
            // A comment.
            VAR mood = "hello"
            CONST max = 3
            /* A block
               comment. */
            === knot ===
            ~ move_character("mechanic", "garage")
            + [Continue]
            * [Leave] -> DONE
            -
            - (greet)
            -> next ->
            - -> boardroom
            {greet < 2: -> greet}
            ->->
            Said. // with a comment
            """);

        Assert.Equal(["Said."], Texts(scan));
    }

    [Fact]
    public void Gathers_WithText_AreParagraphs()
    {
        var scan = Scan("""
            === knot ===
            - (label) COURIER: "Here."
            - - Deeper.
            """);

        Assert.Equal(["COURIER: \"Here.\"", "Deeper."], Texts(scan));
    }

    [Fact]
    public void MultiLineBlocks_KeepTheirText_ButNotTheirConditions()
    {
        var scan = Scan("""
            === knot ===
            {delivery:
            - heiress:
                ~ heiress_power += 10
                The heiress smiles.
            - else: The others frown.
            }
            After.
            """);

        Assert.Equal(["The heiress smiles.", "The others frown.", "After."], Texts(scan));
    }

    [Fact]
    public void TrailingDiverts_AndGlue_AreTakenOff()
    {
        var scan = Scan("""
            === knot ===
            She waits <>
            and goes. -> next
            """);

        Assert.Equal(["She waits", "and goes."], Texts(scan));
    }

    [Fact]
    public void TagsAbove_BelongToTheNextLine_AndTagsAtTheEnd_ToTheirOwn()
    {
        var scan = Scan("""
            === knot ===
            #bark: hello
            #mood: calm
            SHEPARD: "Hello."
            SHEPARD: "Bye." #bark: bye-2 #extra
            """);

        Assert.Equal(["bark: hello", "mood: calm"], scan.Paragraphs[0].Tags);
        Assert.Equal(["bark: bye-2", "extra"], scan.Paragraphs[1].Tags);
    }

    [Fact]
    public void TagsAtTheTopOfAStitch_BelongToItsFirstLine()
    {
        var scan = Scan("""
            === knot ===
            -> farewell
            = farewell
            #bark: another_time
            COURIER: "Another time, then."
            """);

        Assert.Equal(["bark: another_time"], Assert.Single(scan.Paragraphs).Tags);
    }

    [Fact]
    public void Tags_HoldingLogic_StayWhole()
    {
        var scan = Scan("""
            === knot ===
            #bark: hi-{greet}
            MECHANIC: "Hi." #bark: {a ? "x" # "y"}
            """);

        Assert.Equal(["bark: hi-{greet}", "bark: {a ? \"x\" # \"y\"}"], Assert.Single(scan.Paragraphs).Tags);
    }

    [Fact]
    public void AnEscapedHash_IsText()
    {
        var scan = Scan("""
            === knot ===
            Number \#1.
            """);

        var paragraph = Assert.Single(scan.Paragraphs);
        Assert.Equal("Number #1.", paragraph.Text);
        Assert.Empty(paragraph.Tags);
    }

    [Fact]
    public void TagsFollowedByNoLine_InTheirKnot_AreWarnedAbout()
    {
        var scan = Scan("""
            === one ===
            Said.
            #bark: bye
            === two ===
            Next.
            """);

        Assert.All(scan.Paragraphs, paragraph => Assert.Empty(paragraph.Tags));
        Assert.Contains("story.ink:3", Assert.Single(scan.Warnings));
    }

    [Fact]
    public void Includes_AreReadInPlace_RelativeToTheRootsFolder()
    {
        var scan = Scan("""
            First.
            INCLUDE chapter/chapter.ink
            Last.
            """, new Dictionary<string, string>
        {
            ["stories/chapter/chapter.ink"] = "INCLUDE chapter/scene.ink\nChapter.",
            ["stories/chapter/scene.ink"] = "Scene.",
        });

        Assert.Equal(["First.", "Scene.", "Chapter.", "Last."], Texts(scan));
        Assert.Equal(["story.ink", "chapter/scene.ink", "chapter/chapter.ink", "story.ink"],
            scan.Paragraphs.Select(paragraph => paragraph.File));
    }

    [Fact]
    public void AFile_IsReadOnce()
    {
        var scan = Scan("INCLUDE a.ink\nINCLUDE a.ink\nINCLUDE story.ink", new Dictionary<string, string>
        {
            ["stories/a.ink"] = "A.",
        });

        Assert.Equal(["A."], Texts(scan));
    }

    [Fact]
    public void ExcludedFiles_AreSkipped()
    {
        var scan = Scan("INCLUDE a.ink\nINCLUDE barks.ink\nRoot.", new Dictionary<string, string>
        {
            ["stories/a.ink"] = "A.",
            ["stories/barks.ink"] = "Barks.",
        }, "barks.ink");

        Assert.Equal(["A.", "Root."], Texts(scan));
    }

    [Fact]
    public void AMissingInclude_IsWarnedAbout()
    {
        var scan = Scan("INCLUDE gone.ink\nRoot.");

        Assert.Equal(["Root."], Texts(scan));
        Assert.Contains("gone.ink", Assert.Single(scan.Warnings));
    }

    [Fact]
    public void AMissingRoot_IsWarnedAbout()
    {
        var scan = InkSourceScanner.Scan("res://nowhere/story.ink", _ => null, []);

        Assert.Empty(scan.Paragraphs);
        Assert.Contains("res://nowhere/story.ink", Assert.Single(scan.Warnings));
    }

    [Fact]
    public void WindowsLineEndings_AndAByteOrderMark_AreRead()
    {
        var scan = Scan("﻿One.\r\nTwo.\r\n");

        Assert.Equal(["One.", "Two."], Texts(scan));
        Assert.Equal(2, scan.Paragraphs[1].Line);
    }
}
