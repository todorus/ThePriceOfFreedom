using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Voice.Models;

/// <summary>
/// One thing a character says out loud: a single quote from a paragraph they speak, whether it is barked or not.
/// What writers read to author the barks, and what voice actors may record.
/// </summary>
/// <param name="Role">The character who speaks it.</param>
/// <param name="Location">Where it is in the story: its knot, or <c>knot.stitch</c>.</param>
/// <param name="Source">Where it is in the source: <c>the_promise/heiress.ink:16</c>.</param>
/// <param name="Line">The words, without their quote marks.</param>
/// <param name="Paragraph">The whole paragraph the quote is in, as written, with its speaker prefix.</param>
public sealed record DialogueLine(CharacterId Role, string Location, string Source, string Line, string Paragraph);

/// <summary>
/// Finds what characters say among a story's paragraphs. A paragraph is spoken by the character its prefix names,
/// as the game reads it (<see cref="DialogLines.Read"/>), and each quote in it is a line. Paragraphs of other
/// speakers, narration, and a speaker's paragraphs without quotes (what they do or think) give no lines.
/// </summary>
public static class DialogueLines
{
    /// <summary>The lines <paramref name="roles"/> say in <paramref name="paragraphs"/>, in their order.</summary>
    /// <param name="paragraphs">The story's paragraphs, in story order (<see cref="InkSourceScanner.Scan"/>).</param>
    /// <param name="roles">The characters whose lines are wanted.</param>
    public static ImmutableList<DialogueLine> From(IReadOnlyList<InkParagraph> paragraphs, IEnumerable<CharacterId> roles)
    {
        ArgumentNullException.ThrowIfNull(paragraphs);
        ArgumentNullException.ThrowIfNull(roles);

        var wanted = roles.ToList();
        var lines = ImmutableList.CreateBuilder<DialogueLine>();
        foreach (var paragraph in paragraphs)
        {
            // A prefix naming no wanted role reads as narration, and so gives no lines. Its warning is the game's
            // and the bark sheets' to give, as they know every character.
            if (DialogLines.Read(paragraph.Text, wanted).Line is not { Speaker: { } role } line)
                continue;

            foreach (var span in line.Spans.Where(span => span.IsSpeech))
            {
                var words = BarkLines.Unquote(span.Text);
                if (words.Length > 0)
                    lines.Add(new DialogueLine(role, paragraph.Location, paragraph.Source, words, paragraph.Text));
            }
        }
        return lines.ToImmutable();
    }
}
