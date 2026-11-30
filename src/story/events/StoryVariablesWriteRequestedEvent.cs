#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Sets global variables of the story <paramref name="StoryId"/> plays, each of <paramref name="Values"/> by name,
/// such as a chapter's record of power. The node playing it answers with exactly one
/// <see cref="StoryVariablesWrittenEvent"/> or <see cref="StoryVariablesWriteRejectedEvent"/> carrying the same
/// <paramref name="RequestId"/>. It sets all of them or none, and only while it waits for the player, never in the
/// middle of a read. (A story the story service holds suspended takes <see cref="StoryVariablesSetRequestedEvent"/>.)
/// </summary>
public sealed record StoryVariablesWriteRequestedEvent(
    string RequestId, string StoryId, ImmutableDictionary<string, object> Values)
    : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(RequestId), RequestId),
        new(nameof(StoryId), StoryId),
        new(nameof(Values), Values),
    ];
}
