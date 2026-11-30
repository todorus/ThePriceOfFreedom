using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Asks the story service which story to play in place of a placeholder, and whether a suspended story waits to go
/// on. It answers with exactly one <see cref="StorySourceAnsweredEvent"/> carrying the same
/// <paramref name="RequestId"/>.
/// </summary>
public sealed record StorySourceRequestedEvent(string RequestId) : IDomainEvent;
