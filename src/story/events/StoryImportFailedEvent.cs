using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Answers a <see cref="StoryImportRequestedEvent"/>: the file at <paramref name="Path"/> could not be read, or is
/// not a story the game can play. <paramref name="Reason"/> says why, for the writer. The story the service held
/// before, if any, stays.
/// </summary>
public sealed record StoryImportFailedEvent(string RequestId, string Path, string Reason) : IDomainEvent;
