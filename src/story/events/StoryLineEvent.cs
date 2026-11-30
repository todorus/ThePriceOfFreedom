using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story read a line, and any change it made is part of the world by now. When
/// <paramref name="CanContinue"/> is set, the story waits for a <see cref="StoryContinueRequestedEvent"/> with the
/// same <paramref name="Turn"/>. Otherwise a <see cref="StoryChoicesEvent"/> or <see cref="StoryEndedEvent"/> for
/// the same turn follows.
/// </summary>
/// <param name="Turn">Counts the reads of the story; the correlation id of the answer.</param>
public sealed record StoryLineEvent(string StoryId, int Turn, string Text, ImmutableList<string> Tags, bool CanContinue)
    : IDomainEvent;
