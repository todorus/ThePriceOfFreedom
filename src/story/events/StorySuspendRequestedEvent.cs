#nullable enable

using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Picks choice <paramref name="ChoiceIndex"/> of the choices of <paramref name="Turn"/>, like a
/// <see cref="StoryChoiceSelectedEvent"/>, but suspends the story with it instead of reading on: the story is handed
/// to the story service, to go on from when a story node next plays it. The story node answers with exactly one
/// <see cref="StorySuspendedEvent"/> or <see cref="StorySuspendRejectedEvent"/> with the same
/// <paramref name="RequestId"/>; the service answers the first with a <see cref="StorySuspensionStoredEvent"/>.
/// The story waits for every variable in <paramref name="Awaiting"/>, such as the outcome of a mission, to be set
/// with a <see cref="StoryVariablesSetRequestedEvent"/> before it goes on.
/// </summary>
public sealed record StorySuspendRequestedEvent(
    string RequestId, string StoryId, int Turn, int ChoiceIndex, ImmutableHashSet<string>? Awaiting = null)
    : IDomainEvent;
