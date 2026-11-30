namespace InteractiveFiction.Story.Models;

/// <summary>A plain choice: the player picks it by its text.</summary>
public sealed record TextChoice(string Text) : IChoice;

/// <summary>
/// Reads any text as a <see cref="TextChoice"/>. It never fails, so it is the fallback: put it last in a
/// <see cref="MasterChoiceParser"/>, or no parser after it is ever asked.
/// </summary>
public sealed class TextChoiceParser : IChoiceParser
{
    public IChoice Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return new TextChoice(text);
    }

    IChoice? IChoiceParser.Parse(string text) => Parse(text);
}
