namespace InteractiveFiction.Story.Models;

/// <summary>
/// Reads one format of choice text. Each feature that offers choices its own way, such as destinations on the map,
/// adds a parser for its format in its own <c>models/</c> folder; <see cref="MasterChoiceParser"/> combines them.
/// </summary>
public interface IChoiceParser
{
    /// <summary>The choice this text stands for, or <c>null</c> when the text is not in this parser's format.</summary>
    IChoice? Parse(string text);
}
