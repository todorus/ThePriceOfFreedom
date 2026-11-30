using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story set none of the values of the <see cref="StoryVariablesWriteRequestedEvent"/> with this
/// <paramref name="RequestId"/>, for <paramref name="Reason"/>, such as a variable it does not declare or a read
/// running.
/// </summary>
public sealed record StoryVariablesWriteRejectedEvent(string RequestId, string StoryId, string Reason) : IDomainEvent;
