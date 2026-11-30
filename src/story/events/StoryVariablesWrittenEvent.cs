using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>The story set every value of the <see cref="StoryVariablesWriteRequestedEvent"/> with this <paramref name="RequestId"/>.</summary>
public sealed record StoryVariablesWrittenEvent(string RequestId, string StoryId) : IDomainEvent;
