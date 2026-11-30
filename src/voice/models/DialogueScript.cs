using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Voice.Models;

/// <summary>
/// Everything the principal characters say in a story, barked or not, per role, in story order: what writers read to
/// author the barks. The warnings are those found while reading the story.
/// </summary>
/// <param name="Roles">The roles it holds lines for, also those with none, in the order given.</param>
/// <param name="Lines">Their lines, in story order.</param>
/// <param name="Warnings">What could not be read.</param>
public sealed record DialogueScript(
    ImmutableList<CharacterId> Roles, ImmutableList<DialogueLine> Lines, ImmutableList<string> Warnings)
{
    /// <summary>The principal characters, whose lines are voiced.</summary>
    public static readonly ImmutableList<CharacterId> Principals =
    [
        new("mechanic"), new("courier"), new("heiress"), new("father"), new("treasurer"), new("shepard"),
    ];

    /// <summary>The columns of a role's sheet.</summary>
    public static readonly ImmutableList<string> Header = ["Location", "Source", "Line", "Paragraph"];

    /// <summary>The folder the sheets are written to, inside the export folder.</summary>
    public const string FolderName = "dialogue";

    /// <summary>The lines <paramref name="role"/> says, in story order.</summary>
    public ImmutableList<DialogueLine> LinesOf(CharacterId role) =>
        Lines.Where(line => line.Role == role).ToImmutableList();

    /// <summary>The sheet for <paramref name="role"/>, as CSV text: location, source, line, paragraph.</summary>
    public string CsvFor(CharacterId role) =>
        Csv.Write(Header, LinesOf(role).Select(line =>
            (IReadOnlyList<string>)[line.Location, line.Source, line.Line, line.Paragraph]));

    /// <summary>The file a role's sheet is saved as: its id, e.g. <c>shepard.csv</c>.</summary>
    public static string FileNameFor(CharacterId role) => role.Value + ".csv";

    /// <summary>Reads what <paramref name="roles"/> say in a scanned story.</summary>
    /// <param name="scan">The story's source (<see cref="InkSourceScanner.Scan"/>).</param>
    /// <param name="roles">The roles to read; the <see cref="Principals"/> when <c>null</c>.</param>
    public static DialogueScript Read(InkScan scan, IEnumerable<CharacterId>? roles = null)
    {
        ArgumentNullException.ThrowIfNull(scan);
        var wanted = (roles ?? Principals).Distinct().ToImmutableList();
        return new DialogueScript(wanted, DialogueLines.From(scan.Paragraphs, wanted), scan.Warnings);
    }

    public bool Equals(DialogueScript? other) =>
        other is not null && Roles.SequenceEqual(other.Roles) && Lines.SequenceEqual(other.Lines) &&
        Warnings.SequenceEqual(other.Warnings);

    public override int GetHashCode() => HashCode.Combine(Roles.Count, Lines.Count, Warnings.Count);
}
