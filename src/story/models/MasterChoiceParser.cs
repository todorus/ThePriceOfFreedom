using System.Collections.Immutable;

namespace InteractiveFiction.Story.Models;

/// <summary>
/// Reads a choice with the first of its parsers that recognises the text. Order matters: the most specific formats
/// go first, and a <see cref="TextChoiceParser"/> goes last, as the fallback for everything else.
/// </summary>
public sealed class MasterChoiceParser : IChoiceParser
{
    /// <param name="parsers">The parsers to try, in order.</param>
    public MasterChoiceParser(ImmutableList<IChoiceParser> parsers)
    {
        ArgumentNullException.ThrowIfNull(parsers);

        Parsers = parsers;
    }

    public ImmutableList<IChoiceParser> Parsers { get; }

    /// <summary>What the first parser that recognises the text makes of it; <c>null</c> if none does.</summary>
    public IChoice? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        foreach (var parser in Parsers)
            if (parser.Parse(text) is { } choice)
                return choice;
        return null;
    }
}
