namespace InteractiveFiction.Story.Models;

/// <summary>
/// A choice in a parser's format that the parser cannot read, such as a mission with an argument it does not take.
/// Whoever offers the choices rejects it, with <paramref name="Reason"/>, rather than showing it as plain text.
/// </summary>
/// <param name="Text">The choice's text, as the story wrote it.</param>
/// <param name="Reason">Why it cannot be read.</param>
public sealed record MalformedChoice(string Text, string Reason) : IChoice;
