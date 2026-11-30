using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>The story has nothing more to read and no choice to make.</summary>
public sealed record StoryEndedEvent(string StoryId, int Turn) : IDomainEvent;
