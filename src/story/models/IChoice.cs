namespace InteractiveFiction.Story.Models;

/// <summary>
/// What a choice of the story means, once an <see cref="IChoiceParser"/> has read its text: a line to say
/// (<see cref="TextChoice"/>), or something a feature offers in its own way, such as a destination on the map.
/// </summary>
public interface IChoice;
