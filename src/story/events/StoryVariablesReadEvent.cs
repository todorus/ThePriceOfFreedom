#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Answers the <see cref="StoryVariablesReadRequestedEvent"/> with this <paramref name="RequestId"/>: the value of each
/// variable it named, by name. A variable the story does not declare, or a story that is not loaded, gives <c>null</c>.
/// </summary>
public sealed record StoryVariablesReadEvent(
    string RequestId, string StoryId, ImmutableDictionary<string, object?> Values)
    : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(RequestId), RequestId),
        new(nameof(StoryId), StoryId),
        new(nameof(Values), Values),
    ];
}
