using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Dialog.Models;

/// <summary>A run of a line's text: spoken words (in quotes, with the quotes) or narration.</summary>
public sealed record LineSpan(string Text, bool IsSpeech);

/// <summary>
/// One paragraph of the story as the dialog shows it: who speaks it, if anyone, and its text split into speech and
/// narration.
/// </summary>
/// <param name="Speaker">The character the paragraph's prefix names; <c>null</c> for narration.</param>
/// <param name="Spans">The text, without the prefix, in order.</param>
public sealed record DialogLine(CharacterId? Speaker, ImmutableList<LineSpan> Spans)
{
    /// <summary>The text shown, without the speaker prefix.</summary>
    public string Text => string.Concat(Spans.Select(span => span.Text));
}

/// <summary>What reading a line gave: the line, and a warning for the writer if its prefix names no character.</summary>
public sealed record DialogLineReading(DialogLine Line, string? Warning);

/// <summary>
/// Reads the story's paragraphs the way the dialog shows them. A paragraph that starts with a character's id and a
/// colon (<c>CLAIRE: Claire looks up.</c>) is spoken by that character; the prefix is syntax and is not shown.
/// Text in quotes is speech, everything else narration, whoever speaks the paragraph.
/// </summary>
/// <remarks>
/// The id is matched without regard to capitalisation; an exact match wins over one that differs only in case. A
/// prefix that names no character, or more than one, is not syntax: the paragraph is narration, shown as written,
/// and the reading carries a warning so a typo shows up. Speech opens with a straight quote (<c>"</c>), closed by the
/// next one, or a curly one (<c>“</c>), closed by <c>”</c>; other quote marks inside it are part of it. Speech includes its quote marks, and a quote that is not
/// closed runs to the end of the paragraph.
/// </remarks>
public static partial class DialogLines
{
    [GeneratedRegex(@"^\s*(?<id>[A-Za-z_][A-Za-z0-9_-]*)\s*:\s*")]
    private static partial Regex SpeakerPrefix();

    /// <summary>Reads a paragraph.</summary>
    /// <param name="text">The paragraph, as the story read it.</param>
    /// <param name="characters">The ids of every character the world holds.</param>
    public static DialogLineReading Read(string text, IEnumerable<CharacterId> characters)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(characters);

        var prefix = SpeakerPrefix().Match(text);
        if (!prefix.Success)
            return new DialogLineReading(new DialogLine(null, Spans(text)), null);

        var id = prefix.Groups["id"].Value;
        var known = characters.ToList();
        if (known.Contains(new CharacterId(id)))
            return Spoken(new CharacterId(id), text[prefix.Length..]);

        var matches = known.Where(character => string.Equals(character.Value, id, StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .ToList();
        if (matches.Count == 1)
            return Spoken(matches[0], text[prefix.Length..]);

        var warning = matches.Count == 0
            ? $"The line starts with \"{id}:\", but no character has the id \"{id}\"; it is shown as narration."
            : $"The line starts with \"{id}:\", which names several characters ({string.Join(", ", matches)}) " +
              "that differ only in capitalisation; it is shown as narration.";
        return new DialogLineReading(new DialogLine(null, Spans(text)), warning);
    }

    /// <summary>The text split into speech, in quotes, and narration, in order. Empty runs are left out.</summary>
    public static ImmutableList<LineSpan> Spans(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var spans = ImmutableList.CreateBuilder<LineSpan>();
        var run = new StringBuilder();
        char? closer = null; // While in speech: the quote mark that ends it.

        void Flush()
        {
            if (run.Length > 0)
                spans.Add(new LineSpan(run.ToString(), closer is not null));
            run.Clear();
        }

        foreach (var character in text)
        {
            if (closer is null && character is '"' or '“')
            {
                Flush();
                closer = character == '"' ? '"' : '”';
                run.Append(character);
            }
            else if (character == closer)
            {
                run.Append(character);
                Flush();
                closer = null;
            }
            else
                run.Append(character);
        }
        Flush();
        return spans.ToImmutable();
    }

    private static DialogLineReading Spoken(CharacterId speaker, string rest) =>
        new(new DialogLine(speaker, Spans(rest)), null);
}
