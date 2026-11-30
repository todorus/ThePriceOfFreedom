using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Voice.Models;

/// <summary>
/// A line a character barks: a paragraph they speak with a <c>#bark:</c> tag. What a voice actor records, and what
/// the integration report checks against the character's barks.
/// </summary>
/// <param name="Role">The character who speaks it, and so barks.</param>
/// <param name="Tag">The bark as written in the tag, e.g. <c>bye-2</c>: the id voice actors and integrators use.</param>
/// <param name="BarkId">The bark's id, without the variation: <c>bye</c>. As written when the tag is dynamic.</param>
/// <param name="Variation">The variation asked for, counting from 1; <c>null</c> for a random one.</param>
/// <param name="IsDynamic">
/// Whether the tag holds ink logic (<c>#bark: {greeting}</c>), so which bark plays is only known while playing.
/// </param>
/// <param name="Line">What the character says: the speech in quotes, or the paragraph when it has none.</param>
/// <param name="Context">The paragraph before, the paragraph itself and the paragraph after, in the same knot.</param>
/// <param name="Source">Where it is: <c>the_cover_up/shepard.ink:13</c>.</param>
public sealed record BarkLine(
    CharacterId Role, string Tag, string BarkId, int? Variation, bool IsDynamic, string Line, string Context,
    string Source);

/// <summary>Every barked line of a scan, and warnings for the writer about bark tags that are not used.</summary>
public sealed record BarkLineReading(ImmutableList<BarkLine> Lines, ImmutableList<string> Warnings);

/// <summary>
/// Finds the barked lines among a story's paragraphs. A paragraph barks the way the game reads it: its speaker is
/// the character its prefix names (<see cref="DialogLines.Read"/>), and its bark the first <c>#bark:</c> tag
/// (<see cref="Barks.Read"/>). Narration with a bark tag, an unknown prefix and extra bark tags are warnings.
/// </summary>
public static class BarkLines
{
    /// <summary>Marks the paragraph the line is on, in <see cref="BarkLine.Context"/>.</summary>
    public const string LinePrefix = "> ";

    /// <summary>The barked lines in <paramref name="paragraphs"/>, in their order.</summary>
    /// <param name="paragraphs">The story's paragraphs, in story order (<see cref="InkSourceScanner.Scan"/>).</param>
    /// <param name="characters">The ids of every character, so speaker prefixes can be told from text.</param>
    public static BarkLineReading From(IReadOnlyList<InkParagraph> paragraphs, IEnumerable<CharacterId> characters)
    {
        ArgumentNullException.ThrowIfNull(paragraphs);
        ArgumentNullException.ThrowIfNull(characters);

        var known = characters.ToList();
        var lines = ImmutableList.CreateBuilder<BarkLine>();
        var warnings = ImmutableList.CreateBuilder<string>();

        for (var index = 0; index < paragraphs.Count; index++)
        {
            var paragraph = paragraphs[index];
            if (StoryTags.Values(paragraph.Tags, Barks.TagKey).IsEmpty)
                continue;

            var reading = DialogLines.Read(paragraph.Text, known);
            if (reading.Warning is { } prefixWarning)
                warnings.Add($"{paragraph.Source}: {prefixWarning}");

            var bark = Barks.Read(reading.Line.Speaker, paragraph.Tags);
            warnings.AddRange(bark.Warnings.Select(warning => $"{paragraph.Source}: {warning}"));
            if (bark.Speaker is not { } role || bark.Bark is not { } id)
                continue;

            var tag = StoryTags.Values(paragraph.Tags, Barks.TagKey).First(value => value.Length > 0);
            var dynamic = tag.Contains('{');
            lines.Add(new BarkLine(
                role,
                tag,
                dynamic ? tag : id,
                dynamic ? null : bark.Variation,
                dynamic,
                Spoken(reading.Line),
                Context(paragraphs, index),
                paragraph.Source));
        }

        return new BarkLineReading(lines.ToImmutable(), warnings.ToImmutable());
    }

    /// <summary>The speech of the line without its quote marks, or its whole text when it has no speech.</summary>
    private static string Spoken(DialogLine line)
    {
        var speech = line.Spans.Where(span => span.IsSpeech).Select(span => Unquote(span.Text)).ToList();
        return speech.Count > 0 ? string.Join(" ", speech) : line.Text.Trim();
    }

    internal static string Unquote(string speech)
    {
        var text = speech.Trim();
        if (text.Length > 0 && text[0] is '"' or '“')
            text = text[1..];
        if (text.Length > 0 && text[^1] is '"' or '”')
            text = text[..^1];
        return text.Trim();
    }

    /// <summary>The paragraph before, the paragraph and the one after, when they are in the same file and knot.</summary>
    private static string Context(IReadOnlyList<InkParagraph> paragraphs, int index)
    {
        var paragraph = paragraphs[index];
        bool Near(int at) =>
            at >= 0 && at < paragraphs.Count && paragraphs[at].File == paragraph.File &&
            paragraphs[at].Knot == paragraph.Knot;

        var parts = new List<string>(3);
        if (Near(index - 1))
            parts.Add(paragraphs[index - 1].Text);
        parts.Add(LinePrefix + paragraph.Text);
        if (Near(index + 1))
            parts.Add(paragraphs[index + 1].Text);
        return string.Join("\n\n", parts);
    }
}
