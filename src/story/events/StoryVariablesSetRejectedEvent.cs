using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story service did not set the values of the <see cref="StoryVariablesSetRequestedEvent"/> with this
/// <paramref name="RequestId"/>, for <paramref name="Reason"/>, such as no story being suspended. Nothing changed.
/// </summary>
public sealed record StoryVariablesSetRejectedEvent(string RequestId, string Reason) : IDomainEvent;
