using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story service holds the story of the <see cref="StorySuspendedEvent"/> with this
/// <paramref name="RequestId"/>, and hands it to the next story node that asks for its source: the scene that played
/// it may now go.
/// </summary>
public sealed record StorySuspensionStoredEvent(string RequestId, string StoryId) : IDomainEvent;
