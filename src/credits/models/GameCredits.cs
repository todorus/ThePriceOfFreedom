using System.Collections.Immutable;

namespace InteractiveFiction.Credits.Models;

/// <summary>One person who worked on the game: what they did and who they are.</summary>
/// <param name="Role">What they did, such as <c>Writing</c>; shown in bold above the name. May be empty.</param>
/// <param name="Name">Who they are.</param>
public sealed record Credit(string Role, string Name);

/// <summary>What the credits show: the game's title, the line under it, and everyone who worked on it, in order.</summary>
public sealed record GameCredits(string Title, string Subtitle, ImmutableList<Credit> People)
{
    /// <summary>
    /// Whether the credit at <paramref name="position"/> (counting from 0) shows mirrored: its image on the left and its
    /// text on the right. The sides swap with every credit, and the first has its text on the left.
    /// </summary>
    public static bool IsMirrored(int position) => position % 2 != 0;

    /// <summary>
    /// The credits from what a designer wrote: every text is trimmed, and an entry without a name is left out, with a
    /// warning naming its place in the list (counting from 1). <see cref="CreditsReading.Sources"/> tells where in what
    /// the designer wrote each credit kept came from, so what goes with it (an image, its audio) can be found.
    /// </summary>
    public static CreditsReading Of(string? title, string? subtitle, IEnumerable<Credit?> people)
    {
        ArgumentNullException.ThrowIfNull(people);

        var warnings = ImmutableList.CreateBuilder<string>();
        var kept = ImmutableList.CreateBuilder<Credit>();
        var sources = ImmutableList.CreateBuilder<int>();
        var position = 0;
        foreach (var person in people)
        {
            position++;
            var name = person?.Name?.Trim() ?? "";
            if (name.Length == 0)
            {
                warnings.Add($"Credit {position} has no name, so it is left out.");
                continue;
            }
            kept.Add(new Credit(person!.Role?.Trim() ?? "", name));
            sources.Add(position - 1);
        }

        var credits = new GameCredits(title?.Trim() ?? "", subtitle?.Trim() ?? "", kept.ToImmutable());
        return new CreditsReading(credits, warnings.ToImmutable(), sources.ToImmutable());
    }
}

/// <summary>The credits read from what a designer wrote, and a warning per entry left out.</summary>
/// <param name="Credits">The credits to show.</param>
/// <param name="Warnings">A warning per entry left out.</param>
/// <param name="Sources">
/// For each person in <see cref="GameCredits.People"/>, in order, where the designer wrote them: their place in the
/// entries given, counting from 0.
/// </param>
public sealed record CreditsReading(GameCredits Credits, ImmutableList<string> Warnings, ImmutableList<int> Sources);
