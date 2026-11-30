using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Asks the story service to drop the story it holds suspended, if any, such as a mission left in the middle of its
/// drive when a new game starts. It answers with exactly one <see cref="StorySuspensionDroppedEvent"/>.
/// </summary>
public sealed record StorySuspensionDropRequestedEvent(string RequestId) : IDomainEvent;
