using System.Collections.Immutable;

namespace InteractiveFiction.Story.Models;

/// <summary>
/// The optional arguments that follow what a choice names, such as <c>time:1000</c> in
/// <c>MISSION: high_garden time:1000</c>: each a name and a value, by name. A parser that reads a format with arguments
/// reads them with <see cref="Parse"/>, then the ones it knows from <see cref="Values"/>.
/// </summary>
public sealed record ChoiceArguments(ImmutableDictionary<string, string> Values)
{
    /// <summary>No arguments.</summary>
    public static ChoiceArguments Empty { get; } = new(ImmutableDictionary<string, string>.Empty);

    /// <summary>The value of the argument <paramref name="name"/>, if it was given.</summary>
    public bool TryGet(string name, out string value) => Values.TryGetValue(name, out value!);

    /// <summary>
    /// Reads arguments written as <c>name:value</c>, separated by white space, in any order and combination. The name
    /// is everything before the first colon and the value everything after it; neither may be empty. Names are case
    /// sensitive. Every argument must be one of <paramref name="known"/>, and may be given once.
    /// </summary>
    /// <param name="text">The arguments; empty or white space for none.</param>
    /// <param name="known">The names the format understands.</param>
    /// <returns>The arguments, or why the text cannot be read.</returns>
    public static ChoiceArgumentsRead Parse(string text, IReadOnlyCollection<string> known)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(known);

        var values = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (var token in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = token.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0)
                return new ChoiceArgumentsRead.Failed($"\"{token}\" is not an argument: write it as name:value.");

            var name = token[..colon];
            var value = token[(colon + 1)..];
            if (name.Length == 0)
                return new ChoiceArgumentsRead.Failed($"\"{token}\" has no name: write it as name:value.");
            if (value.Length == 0)
                return new ChoiceArgumentsRead.Failed($"The argument \"{name}\" has no value: write it as {name}:value.");
            if (!known.Contains(name, StringComparer.Ordinal))
                return new ChoiceArgumentsRead.Failed(
                    $"\"{name}\" is not an argument this choice takes; it takes {Names(known)}.");
            if (!values.TryAdd(name, value))
                return new ChoiceArgumentsRead.Failed($"The argument \"{name}\" is given more than once.");
        }

        return new ChoiceArgumentsRead.Read(new ChoiceArguments(values.ToImmutable()));
    }

    private static string Names(IReadOnlyCollection<string> known) =>
        known.Count == 0 ? "none" : string.Join(", ", known.Order(StringComparer.Ordinal).Select(name => $"\"{name}\""));
}

/// <summary>What <see cref="ChoiceArguments.Parse"/> made of the text: the arguments, or why it could not read them.</summary>
public abstract record ChoiceArgumentsRead
{
    private ChoiceArgumentsRead()
    {
    }

    /// <summary>The text reads as <paramref name="Arguments"/>.</summary>
    public sealed record Read(ChoiceArguments Arguments) : ChoiceArgumentsRead;

    /// <summary>The text cannot be read, for <paramref name="Reason"/>.</summary>
    public sealed record Failed(string Reason) : ChoiceArgumentsRead;
}
