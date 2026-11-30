using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story node could not suspend as a <see cref="StorySuspendRequestedEvent"/> asked, for
/// <paramref name="Reason"/>, such as a turn it no longer waits for. The story is as it was.
/// </summary>
public sealed record StorySuspendRejectedEvent(string RequestId, string StoryId, string Reason) : IDomainEvent;
