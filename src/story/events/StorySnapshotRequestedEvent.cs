using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Asks the node playing <paramref name="StoryId"/> for its state while it offers the choices of
/// <paramref name="Turn"/>, such as for a save game, without making a choice or changing anything. The node answers
/// with exactly one <see cref="StorySnapshotTakenEvent"/> or <see cref="StorySnapshotRejectedEvent"/> carrying the same
/// <paramref name="RequestId"/>; a story nobody plays is not answered.
/// </summary>
public sealed record StorySnapshotRequestedEvent(string RequestId, string StoryId, int Turn) : IDomainEvent;
