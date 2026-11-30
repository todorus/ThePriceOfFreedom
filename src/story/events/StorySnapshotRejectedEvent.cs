using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story node gave no state for the <see cref="StorySnapshotRequestedEvent"/> with this
/// <paramref name="RequestId"/>, for <paramref name="Reason"/>, such as a turn it no longer offers because the player
/// already chose.
/// </summary>
public sealed record StorySnapshotRejectedEvent(string RequestId, string StoryId, string Reason) : IDomainEvent;
