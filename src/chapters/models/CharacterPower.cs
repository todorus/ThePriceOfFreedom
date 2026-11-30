using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Chapters.Models;

/// <summary>
/// A character's power over a chapter: what it was when the chapter started and what it is now, both within
/// 0 to <see cref="PowerVariables.Max"/>.
/// </summary>
public sealed record CharacterPower(CharacterId Character, int Before, int After);

/// <summary>
/// The ink variables a character's power is kept in, named after the character's id: <c>heiress_power</c> holds the
/// heiress' power now, and <c>heiress_power_at_chapter_start</c> what it was when the chapter started, which the game
/// records as each chapter opens.
/// </summary>
public static class PowerVariables
{
    /// <summary>The most power a character can have: a full bar.</summary>
    public const int Max = 100;

    /// <summary>The variable that holds the character's power now.</summary>
    public static string Current(CharacterId character) => $"{character.Value}_power";

    /// <summary>The variable that holds the character's power at the start of the chapter.</summary>
    public static string AtChapterStart(CharacterId character) => $"{character.Value}_power_at_chapter_start";

    /// <summary>The power as shown: within 0 to <see cref="Max"/>.</summary>
    public static int Clamp(int power) => Math.Clamp(power, 0, Max);
}

/// <summary>What reading the characters' power gave: an entry per character, and a warning per value it could not read.</summary>
public sealed record CharacterPowerReading(ImmutableList<CharacterPower> Powers, ImmutableList<string> Warnings);

/// <summary>Reads the characters' power from the story's variables, for the screen that shows how it shifted.</summary>
public static class CharacterPowers
{
    /// <summary>Every variable to read for <paramref name="characters"/>: each one's power now and at the chapter's start.</summary>
    public static ImmutableList<string> Variables(IEnumerable<CharacterId> characters) =>
        characters.SelectMany(character => new[]
        {
            PowerVariables.Current(character),
            PowerVariables.AtChapterStart(character),
        }).ToImmutableList();

    /// <summary>
    /// Each character's power at the chapter's start and now, in the order given, from <paramref name="values"/>, the
    /// story's variables by name. A variable that is missing or holds no whole number reads as 0, with a warning;
    /// values outside 0 to <see cref="PowerVariables.Max"/> are clamped.
    /// </summary>
    public static CharacterPowerReading Read(
        IEnumerable<CharacterId> characters, IReadOnlyDictionary<string, object?> values)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(values);

        var warnings = ImmutableList.CreateBuilder<string>();
        var powers = characters
            .Select(character => new CharacterPower(
                character,
                Value(PowerVariables.AtChapterStart(character), values, warnings),
                Value(PowerVariables.Current(character), values, warnings)))
            .ToImmutableList();
        return new CharacterPowerReading(powers, warnings.ToImmutable());
    }

    /// <summary>The whole number <paramref name="value"/> holds, if it holds one: an int, or a float without a fraction.</summary>
    public static int? Number(object? value) => value switch
    {
        int number => number,
        long number when number is >= int.MinValue and <= int.MaxValue => (int)number,
        float number when number == MathF.Round(number) => (int)number,
        double number when number == Math.Round(number) => (int)number,
        _ => null,
    };

    private static int Value(string name, IReadOnlyDictionary<string, object?> values, ImmutableList<string>.Builder warnings)
    {
        values.TryGetValue(name, out var value);
        if (Number(value) is { } number)
            return PowerVariables.Clamp(number);

        warnings.Add(value is null
            ? $"The story does not declare {name}, so it reads as 0. Declare it, such as with VAR {name} = 33 (see variables.ink)."
            : $"{name} holds {value}, not a whole number, so it reads as 0.");
        return 0;
    }
}

/// <summary>What the game records as a chapter opens: each character's power now, as their power at the chapter's start.</summary>
public static class ChapterRecord
{
    /// <summary>
    /// The variables to set, from <paramref name="values"/>, the story's variables by name: for each character whose
    /// power the story holds as a whole number, their power at the chapter's start. Each one it cannot read is left
    /// out, with a warning.
    /// </summary>
    public static (ImmutableDictionary<string, object> Writes, ImmutableList<string> Warnings) Writes(
        IEnumerable<CharacterId> characters, IReadOnlyDictionary<string, object?> values)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(values);

        var writes = ImmutableDictionary.CreateBuilder<string, object>(StringComparer.Ordinal);
        var warnings = ImmutableList.CreateBuilder<string>();
        foreach (var character in characters)
        {
            var name = PowerVariables.Current(character);
            values.TryGetValue(name, out var value);
            if (CharacterPowers.Number(value) is { } number)
                writes[PowerVariables.AtChapterStart(character)] = number;
            else
                warnings.Add(value is null
                    ? $"The story does not declare {name}, so its power at the chapter's start is not recorded. Declare it, such as with VAR {name} = 33 (see variables.ink)."
                    : $"{name} holds {value}, not a whole number, so its power at the chapter's start is not recorded.");
        }

        return (writes.ToImmutable(), warnings.ToImmutable());
    }
}
