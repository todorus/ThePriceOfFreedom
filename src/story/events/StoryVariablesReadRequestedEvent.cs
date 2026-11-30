using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Asks the story <paramref name="StoryId"/> plays for the values of its global variables <paramref name="Names"/>,
/// such as the power a screen shows. The node playing it answers with exactly one <see cref="StoryVariablesReadEvent"/>
/// carrying the same <paramref name="RequestId"/>.
/// </summary>
public sealed record StoryVariablesReadRequestedEvent(string RequestId, string StoryId, ImmutableList<string> Names)
    : IDomainEvent;
