using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Asks the story service to load the ink JSON at <paramref name="Path"/> (an absolute path, or a <c>res://</c> or
/// <c>user://</c> one) as the story to test. It answers with exactly one <see cref="StoryImportedEvent"/> or
/// <see cref="StoryImportFailedEvent"/> carrying the same <paramref name="RequestId"/>.
/// </summary>
public sealed record StoryImportRequestedEvent(string RequestId, string Path) : IDomainEvent;
