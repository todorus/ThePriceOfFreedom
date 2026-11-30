using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Dialog.Models;

/// <summary>
/// What a line's tags ask to bark: the speaker and the id of one of their barks, or nothing; and warnings for the
/// writer about bark tags that were not used.
/// </summary>
/// <param name="Speaker">Who barks; <c>null</c> when nothing is barked.</param>
/// <param name="Bark">The bark's id, as written, e.g. <c>bye</c>; <c>null</c> when nothing is barked.</param>
/// <param name="Variation">
/// Which of the bark's variations, counting from 1 as written (<c>bye-2</c> is 2); <c>null</c> for a random one. Not
/// checked against the bark: <see cref="BarkVariations.Pick"/> clamps it to the variations there are.
/// </param>
/// <param name="Warnings">Why a bark tag was not used, in order; empty when every one was.</param>
public sealed record BarkReading(CharacterId? Speaker, string? Bark, int? Variation, ImmutableList<string> Warnings)
{
    public bool Equals(BarkReading? other) =>
        other is not null && Speaker == other.Speaker && Bark == other.Bark && Variation == other.Variation &&
        Warnings.SequenceEqual(other.Warnings);

    public override int GetHashCode() => HashCode.Combine(Speaker, Bark, Variation, Warnings.Count);
}

/// <summary>
/// Reads a line's <c>#bark: &lt;id&gt;</c> or <c>#bark: &lt;id&gt;-&lt;variation&gt;</c> tag. The speaker of the line
/// barks: the id names one of the barks registered on their character, so <c>SHEPARD: …</c> with <c>#bark: bye-2</c>
/// plays the second variation of Shepard's <c>bye</c>, and <c>#bark: bye</c> a random one.
/// </summary>
/// <remarks>
/// The variation is the integer after the last <c>-</c>. When what follows the last <c>-</c> is not an integer, the
/// whole value is the id, with no variation.
/// A line barks at most once. An empty id is skipped; of several ids, the first is barked. Narration has no one to
/// bark, so a bark tag on it is not used. Each tag left unused gives a warning, so a slip shows up in the log. Whether
/// the speaker has a bark with the id is for whoever plays it to tell: barks are presentation data.
/// </remarks>
public static class Barks
{
    /// <summary>The tag key: <c>#bark: &lt;id&gt;</c>.</summary>
    public const string TagKey = "bark";

    /// <summary>Reads the bark of a line.</summary>
    /// <param name="speaker">Who speaks the line (<see cref="DialogLine.Speaker"/>); <c>null</c> for narration.</param>
    /// <param name="tags">The line's ink tags.</param>
    public static BarkReading Read(CharacterId? speaker, IEnumerable<string> tags)
    {
        ArgumentNullException.ThrowIfNull(tags);

        var values = StoryTags.Values(tags, TagKey);
        if (values.IsEmpty)
            return new BarkReading(null, null, null, []);

        var warnings = ImmutableList.CreateBuilder<string>();
        var barks = values.Select(value => (Value: value, Parsed: Parse(value))).ToList();
        if (barks.Any(bark => bark.Parsed.Id.Length == 0))
            warnings.Add("The line has a bark tag without an id (write \"#bark: <id>\" or \"#bark: <id>-<variation>\"); " +
                         "it is skipped.");

        var named = barks.Where(bark => bark.Parsed.Id.Length > 0).ToList();
        if (named.Count == 0)
            return new BarkReading(null, null, null, warnings.ToImmutable());

        var written = string.Join("\", \"", named.Select(bark => bark.Value));
        if (speaker is not { } barker)
        {
            warnings.Add($"The line barks \"{written}\", but it is narration, so no one barks; " +
                         "start it with a character's id and a colon.");
            return new BarkReading(null, null, null, warnings.ToImmutable());
        }

        if (named.Count > 1)
            warnings.Add($"The line has several barks (\"{written}\"); only the first, \"{named[0].Value}\", is barked.");
        var (id, variation) = named[0].Parsed;
        return new BarkReading(barker, id, variation, warnings.ToImmutable());
    }

    /// <summary>The id and the variation of a tag's value: <c>bye-2</c> is <c>bye</c> and 2, <c>bye</c> is <c>bye</c>.</summary>
    private static (string Id, int? Variation) Parse(string value)
    {
        var dash = value.LastIndexOf('-');
        if (dash >= 0 && int.TryParse(value[(dash + 1)..].Trim(), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var variation))
            return (value[..dash].Trim(), variation);
        return (value, null);
    }
}
