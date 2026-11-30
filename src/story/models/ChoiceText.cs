using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace InteractiveFiction.Story.Models;

/// <summary>
/// A choice format that names ids after a prefix, then describes itself, then takes optional arguments, such as
/// <c>MISSION: garage high_garden Deliver the package time:90</c>.
/// </summary>
/// <param name="Prefix">What the text starts with, such as <c>MISSION:</c>; case matters.</param>
/// <param name="Subject">What the choice is called in a reason, such as <c>mission</c>.</param>
/// <param name="Ids">What each id names, in order, such as <c>start location</c>; at least one.</param>
/// <param name="Arguments">The names of the arguments the format takes.</param>
public sealed record ChoiceTextFormat(
    string Prefix,
    string Subject,
    ImmutableList<string> Ids,
    ImmutableHashSet<string> Arguments);

/// <summary>What <see cref="ChoiceText.Read"/> made of a choice in its format.</summary>
public abstract record ChoiceTextRead
{
    private ChoiceTextRead()
    {
    }

    /// <summary>
    /// The text reads as <paramref name="Ids"/>, in the format's order, <paramref name="Description"/> and
    /// <paramref name="Arguments"/>.
    /// </summary>
    public sealed record Read(ImmutableList<string> Ids, string Description, ChoiceArguments Arguments) : ChoiceTextRead;

    /// <summary>The text is in the format, but cannot be read, for <paramref name="Reason"/>.</summary>
    public sealed record Failed(string Reason) : ChoiceTextRead;
}

/// <summary>
/// Reads choice text written as <c>PREFIX: &lt;id&gt;… &lt;description&gt; [name:value …]</c>:
/// <list type="bullet">
/// <item>The text is trimmed, starts with the prefix (case matters), and the space after the colon is optional.</item>
/// <item>The ids follow, one word each, as many as the format names.</item>
/// <item>The arguments are the words at the end that hold a colon, read with <see cref="ChoiceArguments.Parse"/>.</item>
/// <item>The description is everything in between, as written; it may not be empty. So it cannot end in a word that
/// holds a colon, which would be read as an argument.</item>
/// </list>
/// It only reads the text: whether the world holds what the ids name is for whoever offers the choice to check.
/// </summary>
public static partial class ChoiceText
{
    /// <summary>
    /// Reads <paramref name="text"/> in <paramref name="format"/>: <c>null</c> when it does not start with the prefix,
    /// else what it says or why it cannot be read.
    /// </summary>
    public static ChoiceTextRead? Read(string text, ChoiceTextFormat format)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(format);
        if (format.Ids.IsEmpty)
            throw new ArgumentException("A choice format names at least one id.", nameof(format));

        var trimmed = text.Trim();
        if (!trimmed.StartsWith(format.Prefix, StringComparison.Ordinal))
            return null;

        var rest = trimmed[format.Prefix.Length..];
        var words = Word().Matches(rest);

        var ids = ImmutableList.CreateBuilder<string>();
        for (var i = 0; i < format.Ids.Count; i++)
        {
            if (i >= words.Count)
                return new ChoiceTextRead.Failed($"The {format.Subject} names no {format.Ids[i]}.");
            var id = words[i].Value;
            if (id.Contains(':', StringComparison.Ordinal))
                return new ChoiceTextRead.Failed(
                    $"The {format.Subject} names no {format.Ids[i]} before its arguments: \"{id}\" is an argument.");
            ids.Add(id);
        }

        var end = words.Count;
        while (end > ids.Count && words[end - 1].Value.Contains(':', StringComparison.Ordinal))
            end--;

        if (end == ids.Count)
            return new ChoiceTextRead.Failed(
                $"The {format.Subject} has no description: write it after the {format.Ids[^1]}, before any argument.");

        var arguments = string.Join(" ", words.Skip(end).Select(word => word.Value));
        ChoiceArguments read;
        switch (ChoiceArguments.Parse(arguments, format.Arguments))
        {
            case ChoiceArgumentsRead.Failed failed:
                return new ChoiceTextRead.Failed(failed.Reason);
            case ChoiceArgumentsRead.Read ok:
                read = ok.Arguments;
                break;
            default:
                throw new InvalidOperationException("ChoiceArguments.Parse gave neither arguments nor a reason.");
        }

        var first = words[ids.Count];
        var last = words[end - 1];
        var description = rest[first.Index..(last.Index + last.Length)];
        return new ChoiceTextRead.Read(ids.ToImmutable(), description, read);
    }

    [GeneratedRegex(@"\S+")]
    private static partial Regex Word();
}
