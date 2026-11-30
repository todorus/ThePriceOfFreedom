using System.Collections.Immutable;
using System.Globalization;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Voice.Models;

/// <summary>How far a character's bark is integrated, the worst first.</summary>
public enum BarkStatus
{
    /// <summary>A line barks it, but the speaker has no bark with that id: nothing plays.</summary>
    MissingBark,

    /// <summary>The bark lists a recording whose file is not there, or has no recordings at all.</summary>
    MissingFile,

    /// <summary>A line asks for a variation the bark does not have; the game plays the nearest one instead.</summary>
    MissingVariation,

    /// <summary>The tag holds ink logic, so which bark plays is only known while playing.</summary>
    Dynamic,

    /// <summary>It plays, but the recordings are shared with other characters, such as the placeholder library.</summary>
    Shared,

    /// <summary>It plays, from recordings of the character's own.</summary>
    Ok,

    /// <summary>Registered on the character, but no line barks it.</summary>
    Unused,
}

/// <summary>One bark of one character in the integration report.</summary>
/// <param name="Character">The character.</param>
/// <param name="CharacterName">Their display name.</param>
/// <param name="BarkId">The bark's id: the registered one, or as written when it is missing or dynamic.</param>
/// <param name="Status">How far it is integrated.</param>
/// <param name="UsedOn">Where lines bark it (<c>file:line</c>), in story order.</param>
/// <param name="Requested">The variations lines ask for, counting from 1, in order; <c>null</c> stands for random.</param>
/// <param name="Bark">The registered bark; <c>null</c> when it is missing or dynamic.</param>
/// <param name="SharedWith">The other characters with the same recordings.</param>
/// <param name="Details">What is wrong, for people, or empty.</param>
public sealed record BarkIntegrationRow(
    CharacterId Character, string CharacterName, string BarkId, BarkStatus Status, ImmutableList<string> UsedOn,
    ImmutableList<int?> Requested, RegisteredBark? Bark, ImmutableList<CharacterId> SharedWith, string Details)
{
    /// <summary>How many variations can play.</summary>
    public int Variations => Bark?.Playable ?? 0;

    /// <summary>Whether it has more than one recording to play.</summary>
    public bool HasVariations => Variations > 1;

    /// <summary>The variations asked for, for people: <c>random, 2</c>.</summary>
    public string RequestedText =>
        string.Join(", ", Requested.Distinct().OrderBy(value => value ?? int.MinValue)
            .Select(value => value?.ToString(CultureInfo.InvariantCulture) ?? "random"));

    /// <summary>Where the recordings come from, for people.</summary>
    public string SourceText => Bark is null
        ? ""
        : SharedWith.IsEmpty
            ? Bark.ResourcePath
            : $"{Bark.ResourcePath} (shared with {SharedWith.Count})";

    public bool Equals(BarkIntegrationRow? other) =>
        other is not null && Character == other.Character && CharacterName == other.CharacterName &&
        BarkId == other.BarkId && Status == other.Status && UsedOn.SequenceEqual(other.UsedOn) &&
        Requested.SequenceEqual(other.Requested) && Equals(Bark, other.Bark) &&
        SharedWith.SequenceEqual(other.SharedWith) && Details == other.Details;

    public override int GetHashCode() => HashCode.Combine(Character, BarkId, Status);
}

/// <summary>
/// Which barks a story's lines use are in the game, per character: every bark a line barks or a character registers,
/// with its status. What the person integrating the recordings works from.
/// </summary>
public sealed record BarkIntegrationReport(ImmutableList<BarkIntegrationRow> Rows)
{
    /// <summary>The columns of the exported report.</summary>
    public static readonly ImmutableList<string> Header =
    [
        "Character", "Bark Id", "Status", "Used On", "Lines", "Requested", "Variations", "Has Variations", "Source",
        "Details",
    ];

    /// <summary>The name people read for a status.</summary>
    public static string NameOf(BarkStatus status) => status switch
    {
        BarkStatus.MissingBark => "Missing bark",
        BarkStatus.MissingFile => "Missing file",
        BarkStatus.MissingVariation => "Missing variation",
        BarkStatus.Dynamic => "Dynamic",
        BarkStatus.Shared => "Shared",
        BarkStatus.Ok => "OK",
        BarkStatus.Unused => "Unused",
        _ => status.ToString(),
    };

    /// <summary>How many rows have each status, for every status, the worst first.</summary>
    public ImmutableList<(BarkStatus Status, int Count)> Summary =>
        Enum.GetValues<BarkStatus>().Select(status => (status, Rows.Count(row => row.Status == status)))
            .ToImmutableList();

    /// <summary>The report as CSV text.</summary>
    public string ToCsv(bool includeUnused = true) =>
        Csv.Write(Header, Rows.Where(row => includeUnused || row.Status != BarkStatus.Unused).Select(row =>
            (IReadOnlyList<string>)
            [
                row.CharacterName.Length > 0 ? $"{row.CharacterName} ({row.Character.Value})" : row.Character.Value,
                row.BarkId,
                NameOf(row.Status),
                row.UsedOn.Count.ToString(CultureInfo.InvariantCulture),
                string.Join("\n", row.UsedOn),
                row.RequestedText,
                row.Variations.ToString(CultureInfo.InvariantCulture),
                row.HasVariations ? "Yes" : "No",
                row.SourceText,
                row.Details,
            ]));

    /// <summary>Checks every barked line of <paramref name="script"/> against the barks in <paramref name="catalog"/>.</summary>
    public static BarkIntegrationReport Build(VoiceScript script, BarkCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(catalog);

        var rows = new List<(int Order, BarkIntegrationRow Row)>();
        var characters = catalog.Characters.ToList();
        foreach (var role in script.Roles.Where(role => catalog.Of(role) is null))
            characters.Add(new CharacterBarks(role, "", []));

        for (var order = 0; order < characters.Count; order++)
        {
            var character = characters[order];
            var lines = script.LinesOf(character.Character);
            foreach (var row in RowsOf(character, lines, catalog))
                rows.Add((order, row));
        }

        return new BarkIntegrationReport(rows
            .OrderBy(entry => entry.Order)
            .ThenBy(entry => entry.Row.Status)
            .ThenBy(entry => entry.Row.BarkId, StringComparer.OrdinalIgnoreCase)
            .Select(entry => entry.Row)
            .ToImmutableList());
    }

    private static IEnumerable<BarkIntegrationRow> RowsOf(
        CharacterBarks character, ImmutableList<BarkLine> lines, BarkCatalog catalog)
    {
        var name = character.Name;

        foreach (var dynamic in lines.Where(line => line.IsDynamic).GroupBy(line => line.Tag, StringComparer.Ordinal))
            yield return new BarkIntegrationRow(
                character.Character, name, dynamic.Key, BarkStatus.Dynamic,
                dynamic.Select(line => line.Source).ToImmutableList(), [], null, [],
                "Ink logic picks the bark while playing; play the lines to check it.");

        var resolved = lines.Where(line => !line.IsDynamic)
            .Select(line => (Line: line, Bark: character.Find(line.BarkId)))
            .ToList();

        foreach (var missing in resolved.Where(entry => entry.Bark is null)
                     .GroupBy(entry => entry.Line.BarkId, StringComparer.OrdinalIgnoreCase))
            yield return new BarkIntegrationRow(
                character.Character, name, missing.First().Line.BarkId, BarkStatus.MissingBark,
                missing.Select(entry => entry.Line.Source).ToImmutableList(),
                missing.Select(entry => entry.Line.Variation).ToImmutableList(), null, [],
                $"No bark with the id \"{missing.First().Line.BarkId}\" is registered on {Label(character)}, " +
                "so these lines play nothing.");

        // By reference: two characters, or two entries of one, can hold equal barks.
        var used = new Dictionary<RegisteredBark, List<BarkLine>>(ReferenceEqualityComparer.Instance);
        foreach (var (line, bark) in resolved)
        {
            if (bark is null)
                continue;
            if (!used.TryGetValue(bark, out var list))
                used[bark] = list = [];
            list.Add(line);
        }

        foreach (var bark in character.Barks)
        {
            var shared = catalog.SharedWith(character.Character, bark);
            if (!used.TryGetValue(bark, out var barking))
            {
                var shadowed = !ReferenceEquals(character.Find(bark.Id), bark);
                yield return new BarkIntegrationRow(
                    character.Character, name, bark.Id, BarkStatus.Unused, [], [], bark, shared,
                    shadowed ? $"An earlier bark with the id \"{bark.Id}\" plays instead of this one." : "");
                continue;
            }

            var requested = barking.Select(line => line.Variation).ToImmutableList();
            var (status, details) = Check(bark, requested, shared);
            yield return new BarkIntegrationRow(
                character.Character, name, bark.Id, status, barking.Select(line => line.Source).ToImmutableList(),
                requested, bark, shared, details);
        }
    }

    private static (BarkStatus Status, string Details) Check(
        RegisteredBark bark, ImmutableList<int?> requested, ImmutableList<CharacterId> shared)
    {
        var problems = new List<string>();
        var status = BarkStatus.Ok;

        var missing = bark.Missing.Select(clip => clip.Path).ToList();
        if (missing.Count > 0)
        {
            problems.Add("Missing " + (missing.Count == 1 ? "file" : "files") + ": " + string.Join(", ", missing) + ".");
            status = BarkStatus.MissingFile;
        }
        if (bark.Playable == 0)
        {
            problems.Add("It has no recordings to play.");
            status = BarkStatus.MissingFile;
        }

        var absent = requested.OfType<int>().Where(variation => variation < 1 || variation > bark.Playable)
            .Distinct().Order().ToList();
        if (absent.Count > 0 && bark.Playable > 0)
        {
            problems.Add($"Lines ask for variation {string.Join(", ", absent)}, but it has " +
                         $"{bark.Playable}; the nearest plays instead.");
            if (status == BarkStatus.Ok)
                status = BarkStatus.MissingVariation;
        }

        if (bark.EmptySlots > 0)
            problems.Add($"{bark.EmptySlots} empty clip {(bark.EmptySlots == 1 ? "slot is" : "slots are")} skipped.");

        if (!shared.IsEmpty)
        {
            problems.Add($"Shared with {shared.Count} other {(shared.Count == 1 ? "character" : "characters")}.");
            if (status == BarkStatus.Ok)
                status = BarkStatus.Shared;
        }

        return (status, string.Join(" ", problems));
    }

    private static string Label(CharacterBarks character) =>
        character.Name.Length > 0 ? $"{character.Name} ({character.Character.Value})" : character.Character.Value;

    public bool Equals(BarkIntegrationReport? other) => other is not null && Rows.SequenceEqual(other.Rows);

    public override int GetHashCode() => Rows.Count;
}
