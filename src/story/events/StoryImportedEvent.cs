using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Answers a <see cref="StoryImportRequestedEvent"/>: the story service holds the story as
/// <paramref name="StoryId"/>, and plays it wherever a story node plays imported stories.
/// </summary>
public sealed record StoryImportedEvent(string RequestId, string StoryId) : IDomainEvent;
