using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story service set the values of the <see cref="StoryVariablesSetRequestedEvent"/> with this
/// <paramref name="RequestId"/> on the suspended story <paramref name="StoryId"/>; they take effect when it goes on.
/// </summary>
public sealed record StoryVariablesSetEvent(string RequestId, string StoryId) : IDomainEvent;
