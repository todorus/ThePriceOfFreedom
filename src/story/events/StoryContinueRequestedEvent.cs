using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Asks the story to read its next line, answering the <see cref="StoryLineEvent"/> of <paramref name="Turn"/>. A
/// request for any other turn is ignored, so a late or repeated click cannot skip a line.
/// </summary>
public sealed record StoryContinueRequestedEvent(string StoryId, int Turn) : IDomainEvent;
