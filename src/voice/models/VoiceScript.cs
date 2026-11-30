using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Voice.Models;

/// <summary>
/// What the voice actors record: every barked line of a story, per role, in story order, and the warnings found
/// while reading the story.
/// </summary>
public sealed record VoiceScript(ImmutableList<BarkLine> Lines, ImmutableList<string> Warnings)
{
    /// <summary>The columns of a role's sheet.</summary>
    public static readonly ImmutableList<string> Header = ["Bark Id", "Line", "Context"];

    /// <summary>Every role with a barked line, by id.</summary>
    public ImmutableList<CharacterId> Roles =>
        Lines.Select(line => line.Role).Distinct().OrderBy(role => role.Value, StringComparer.Ordinal)
            .ToImmutableList();

    /// <summary>The lines <paramref name="role"/> barks, in story order.</summary>
    public ImmutableList<BarkLine> LinesOf(CharacterId role) => Lines.Where(line => line.Role == role).ToImmutableList();

    /// <summary>The sheet for <paramref name="role"/>, as CSV text: bark id, line, context.</summary>
    public string CsvFor(CharacterId role) =>
        Csv.Write(Header, LinesOf(role).Select(line => (IReadOnlyList<string>)[line.Tag, line.Line, line.Context]));

    /// <summary>The file a role's sheet is saved as: its id, e.g. <c>shepard.csv</c>.</summary>
    public static string FileNameFor(CharacterId role) => role.Value + ".csv";

    /// <summary>Reads the voice script of a story: its barked lines and every warning on the way.</summary>
    public static VoiceScript Read(InkScan scan, IEnumerable<CharacterId> characters)
    {
        ArgumentNullException.ThrowIfNull(scan);
        var reading = BarkLines.From(scan.Paragraphs, characters);
        return new VoiceScript(reading.Lines, scan.Warnings.AddRange(reading.Warnings));
    }

    public bool Equals(VoiceScript? other) =>
        other is not null && Lines.SequenceEqual(other.Lines) && Warnings.SequenceEqual(other.Warnings);

    public override int GetHashCode() => HashCode.Combine(Lines.Count, Warnings.Count);
}
