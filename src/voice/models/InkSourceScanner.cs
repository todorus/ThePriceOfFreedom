using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace InteractiveFiction.Voice.Models;

/// <summary>
/// One paragraph of ink source: a line of text the story prints, as it stands in the file, with the tags ink gives
/// it.
/// </summary>
/// <param name="File">The file it is in, relative to the root story's folder, e.g. <c>the_cover_up/shepard.ink</c>.</param>
/// <param name="Line">Its line number in the file, from 1.</param>
/// <param name="Knot">The knot it is in; empty above the first knot.</param>
/// <param name="Text">The text, with its tags, glue and trailing diverts taken off; a speaker prefix stays.</param>
/// <param name="Tags">Its tags, as ink reads them (<c>bark: bye-2</c>), from above the line and from its end.</param>
/// <param name="Stitch">The stitch it is in, within its knot; empty above the knot's first stitch.</param>
public sealed record InkParagraph(
    string File, int Line, string Knot, string Text, ImmutableList<string> Tags, string Stitch = "")
{
    /// <summary>Where it is, for people: <c>the_cover_up/shepard.ink:13</c>.</summary>
    public string Source => $"{File}:{Line}";

    /// <summary>Where it is in the story, as ink addresses it: the knot, or <c>knot.stitch</c> inside a stitch.</summary>
    public string Location => Stitch.Length == 0 ? Knot : $"{Knot}.{Stitch}";

    public bool Equals(InkParagraph? other) =>
        other is not null && File == other.File && Line == other.Line && Knot == other.Knot &&
        Stitch == other.Stitch && Text == other.Text && Tags.SequenceEqual(other.Tags);

    public override int GetHashCode() => HashCode.Combine(File, Line, Knot, Stitch, Text);
}

/// <summary>What <see cref="InkSourceScanner.Scan"/> found: every paragraph in story order, and what it could not read.</summary>
public sealed record InkScan(ImmutableList<InkParagraph> Paragraphs, ImmutableList<string> Warnings);

/// <summary>
/// Reads the paragraphs of an ink story from its source files, following its <c>INCLUDE</c>s, without compiling or
/// playing it. It reads every paragraph that is written, whichever branch it is on, so the paragraphs are in the
/// order of the source, not of a play-through.
/// </summary>
/// <remarks>
/// <para>
/// A paragraph is a line of text. Not paragraphs: comments (<c>//</c> and <c>/* */</c>), <c>INCLUDE</c>,
/// <c>VAR</c>, <c>CONST</c> and <c>LIST</c> declarations, logic (<c>~</c>), knot and stitch headers, choices
/// (<c>*</c> and <c>+</c>), the condition lines of a multi-line <c>{…}</c> block, and lines left empty once their
/// diverts and inline logic are taken off, such as <c>-&gt; next -&gt;</c> or <c>{x &lt; 2: -&gt; x}</c>. A gather
/// (<c>- </c>, with or without a <c>(label)</c>) is a paragraph when text follows it.
/// </para>
/// <para>
/// Tags go where ink puts them: a line of tags belongs to the next paragraph, so a tag above a line or at the top of
/// a knot or stitch is that line's, and tags at the end of a line are its own. Tags left over at the end of a knot
/// belong to no paragraph and are reported.
/// </para>
/// <para>
/// <c>INCLUDE</c> paths are relative to the root story's folder, as in inky. A file is read once, at its first
/// <c>INCLUDE</c>. An excluded file is skipped, with the files only it includes.
/// </para>
/// </remarks>
public static partial class InkSourceScanner
{
    [GeneratedRegex(@"^={2,}\s*(?:function\s+)?(?<name>[A-Za-z_][A-Za-z0-9_]*)")]
    private static partial Regex KnotHeader();

    [GeneratedRegex(@"^=\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)")]
    private static partial Regex StitchHeader();

    [GeneratedRegex(@"^(?:INCLUDE|VAR|CONST|LIST|EXTERNAL)\b")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"^\s*\((?<label>[A-Za-z_][A-Za-z0-9_]*)\)\s*")]
    private static partial Regex GatherLabel();

    [GeneratedRegex(@"->\s*->|->\s*[A-Za-z_][A-Za-z0-9_.]*(?:\s*\([^)]*\))?(?:\s*->)?|->")]
    private static partial Regex Divert();

    /// <summary>Reads the story <paramref name="rootPath"/> and every file it includes.</summary>
    /// <param name="rootPath">The root story file, e.g. <c>res://content/stories/story/story.ink</c>.</param>
    /// <param name="readFile">Reads a file by its path; <c>null</c> when there is no such file.</param>
    /// <param name="excluded">Files to skip, relative to the root's folder, e.g. <c>barks.ink</c>.</param>
    public static InkScan Scan(string rootPath, Func<string, string?> readFile, IEnumerable<string> excluded)
    {
        ArgumentException.ThrowIfNullOrEmpty(rootPath);
        ArgumentNullException.ThrowIfNull(readFile);
        ArgumentNullException.ThrowIfNull(excluded);

        var normalized = rootPath.Replace('\\', '/');
        var slash = normalized.LastIndexOf('/');
        var folder = slash < 0 ? "" : normalized[..(slash + 1)];
        var rootName = normalized[(slash + 1)..];
        var skip = excluded.Select(Normalize).Where(path => path.Length > 0).ToHashSet(StringComparer.Ordinal);

        var paragraphs = ImmutableList.CreateBuilder<InkParagraph>();
        var warnings = ImmutableList.CreateBuilder<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var state = new ScanState();

        void Read(string file, string? includedFrom)
        {
            if (!visited.Add(file) || skip.Contains(file))
                return;

            var source = readFile(folder + file);
            if (source is null)
            {
                warnings.Add(includedFrom is null
                    ? $"The story \"{rootPath}\" could not be read."
                    : $"{includedFrom} includes \"{file}\", which could not be read.");
                return;
            }

            ReadFile(file, source, state, paragraphs, warnings, (include, at) => Read(include, at));
        }

        Read(Normalize(rootName), null);
        state.EndKnot(warnings);
        return new InkScan(paragraphs.ToImmutable(), warnings.ToImmutable());
    }

    private static string Normalize(string path) => path.Replace('\\', '/').Trim().TrimStart('/');

    /// <summary>
    /// What carries from one line to the next, also across files: the knot and stitch, and tags waiting for a line.
    /// </summary>
    private sealed class ScanState
    {
        public string Knot = "";
        public string Stitch = "";
        public string? PendingSource;
        public readonly List<string> PendingTags = [];

        public void EndKnot(ImmutableList<string>.Builder warnings)
        {
            if (PendingTags.Count > 0)
                warnings.Add($"{PendingSource}: the tags \"{string.Join("\", \"", PendingTags)}\" are followed by no " +
                             "line before the knot ends, so they belong to no line.");
            PendingTags.Clear();
            PendingSource = null;
        }
    }

    private static void ReadFile(
        string file, string source, ScanState state, ImmutableList<InkParagraph>.Builder paragraphs,
        ImmutableList<string>.Builder warnings, Action<string, string> include)
    {
        var lines = source.TrimStart('﻿').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var inBlockComment = false;
        var braceDepth = 0; // Depth of multi-line { … } blocks open at the start of the line.

        for (var index = 0; index < lines.Length; index++)
        {
            var number = index + 1;
            var line = StripComments(lines[index], ref inBlockComment).Trim();
            if (line.Length == 0)
                continue;

            if (line.StartsWith("INCLUDE", StringComparison.Ordinal) && Declaration().IsMatch(line))
            {
                include(Normalize(line["INCLUDE".Length..]), $"{file}:{number}");
                continue;
            }

            var knot = KnotHeader().Match(line);
            if (knot.Success)
            {
                state.EndKnot(warnings);
                state.Knot = knot.Groups["name"].Value;
                state.Stitch = "";
                braceDepth = 0;
                continue;
            }
            var stitch = StitchHeader().Match(line);
            if (stitch.Success)
            {
                state.Stitch = stitch.Groups["name"].Value;
                continue;
            }
            if (Declaration().IsMatch(line) || line.StartsWith('~'))
                continue;
            if (line[0] is '*' or '+')
                continue;

            var depthBefore = braceDepth;
            braceDepth = Math.Max(0, braceDepth + BraceBalance(line));

            // The condition lines of a multi-line block: "{x:", "- y:", "- else:", "}".
            if (depthBefore == 0 && braceDepth > 0)
                continue;
            if (depthBefore > 0 && line[0] == '}')
                continue;
            if (depthBefore > 0 && line[0] == '-' && !line.StartsWith("->", StringComparison.Ordinal))
            {
                var colon = line.IndexOf(':');
                if (colon < 0)
                    continue;
                line = line[(colon + 1)..].Trim();
                if (line.Length == 0)
                    continue;
            }

            line = StripGather(line);
            var (text, tags) = SplitTags(line);

            if (text.Length == 0 || IsLogicOnly(text))
            {
                if (tags.Count > 0)
                {
                    state.PendingSource ??= $"{file}:{number}";
                    state.PendingTags.AddRange(tags);
                }
                continue;
            }

            var all = state.PendingTags.Concat(tags).ToImmutableList();
            state.PendingTags.Clear();
            state.PendingSource = null;
            paragraphs.Add(new InkParagraph(file, number, state.Knot, text, all, state.Stitch));
        }
    }

    /// <summary>The line without its <c>//</c> and <c>/* */</c> comments.</summary>
    private static string StripComments(string line, ref bool inBlockComment)
    {
        var result = new StringBuilder();
        for (var i = 0; i < line.Length; i++)
        {
            if (inBlockComment)
            {
                if (line[i] == '*' && i + 1 < line.Length && line[i + 1] == '/')
                {
                    inBlockComment = false;
                    i++;
                }
                continue;
            }
            if (line[i] == '\\' && i + 1 < line.Length)
            {
                result.Append(line, i, 2);
                i++;
                continue;
            }
            if (line[i] == '/' && i + 1 < line.Length && line[i + 1] == '/')
                break;
            if (line[i] == '/' && i + 1 < line.Length && line[i + 1] == '*')
            {
                inBlockComment = true;
                i++;
                continue;
            }
            result.Append(line[i]);
        }
        return result.ToString();
    }

    /// <summary>The line without a leading gather (<c>- </c>, <c>- - </c>) and its <c>(label)</c>.</summary>
    private static string StripGather(string line)
    {
        var rest = line;
        while (rest.Length > 0 && rest[0] == '-' && !rest.StartsWith("->", StringComparison.Ordinal))
            rest = rest[1..].TrimStart();
        if (rest.Length != line.Length)
            rest = GatherLabel().Replace(rest, "", 1);
        return rest.Trim();
    }

    /// <summary>
    /// The line's text and its tags. A tag runs from a <c>#</c> outside braces to the next one or the end; an escaped
    /// <c>\#</c> is text. Glue (<c>&lt;&gt;</c>) and diverts at the end are taken off the text.
    /// </summary>
    private static (string Text, List<string> Tags) SplitTags(string line)
    {
        var tags = new List<string>();
        var text = new StringBuilder();
        StringBuilder? tag = null;
        var depth = 0;

        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];
            if (character == '\\' && i + 1 < line.Length)
            {
                (tag ?? text).Append(line[i + 1]);
                i++;
                continue;
            }
            if (character == '{')
                depth++;
            else if (character == '}')
                depth = Math.Max(0, depth - 1);
            if (character == '#' && depth == 0)
            {
                if (tag is not null)
                    tags.Add(tag.ToString().Trim());
                tag = new StringBuilder();
                continue;
            }
            (tag ?? text).Append(character);
        }
        if (tag is not null)
            tags.Add(tag.ToString().Trim());

        var cleaned = text.ToString().Replace("<>", "");
        cleaned = TrailingDiverts(cleaned).Trim();
        return (cleaned, tags.Where(value => value.Length > 0).ToList());
    }

    /// <summary>The text without the diverts it ends on (<c>-&gt; next -&gt;</c>, <c>-&gt;-&gt;</c>, <c>-&gt; DONE</c>).</summary>
    private static string TrailingDiverts(string text)
    {
        var arrow = IndexOutsideBraces(text, "->");
        return arrow < 0 ? text : text[..arrow];
    }

    private static int IndexOutsideBraces(string text, string value)
    {
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '{')
                depth++;
            else if (text[i] == '}')
                depth = Math.Max(0, depth - 1);
            else if (depth == 0 && string.CompareOrdinal(text, i, value, 0, value.Length) == 0)
                return i;
        }
        return -1;
    }

    /// <summary>Whether nothing would be printed but what inline logic prints: only <c>{…}</c> blocks and diverts.</summary>
    private static bool IsLogicOnly(string text)
    {
        var outside = new StringBuilder();
        var depth = 0;
        foreach (var character in text)
        {
            if (character == '{')
                depth++;
            else if (character == '}')
                depth = Math.Max(0, depth - 1);
            else if (depth == 0)
                outside.Append(character);
        }
        if (depth > 0)
            return false;
        // A block holding a divert or a condition only is logic; one that prints a value ({name}) is text, but on a
        // line of its own it is nothing a voice actor can read either.
        return Divert().Replace(outside.ToString(), "").Trim().Length == 0;
    }

    /// <summary>Opening minus closing braces on the line.</summary>
    private static int BraceBalance(string line)
    {
        var balance = 0;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '\\')
            {
                i++;
                continue;
            }
            if (line[i] == '{')
                balance++;
            else if (line[i] == '}')
                balance--;
        }
        return balance;
    }
}
