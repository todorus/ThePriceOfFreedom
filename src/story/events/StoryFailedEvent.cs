using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story stopped: it could not be loaded, a read failed (the read's changes are discarded), or the world
/// rejected a read's changes. It accepts no more requests.
/// </summary>
public sealed record StoryFailedEvent(string StoryId, int Turn, string Reason) : IDomainEvent;
