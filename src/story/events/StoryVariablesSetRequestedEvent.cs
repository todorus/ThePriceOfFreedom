#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Sets ink variables on the story the story service holds suspended, to take effect when it goes on: each of
/// <paramref name="Values"/> by name, such as the outcome of the mission it was suspended for. The service answers with
/// exactly one <see cref="StoryVariablesSetEvent"/> or <see cref="StoryVariablesSetRejectedEvent"/> carrying the same
/// <paramref name="RequestId"/>. It takes only the variables the story awaits (<c>SuspendedStory.Awaiting</c>).
/// </summary>
public sealed record StoryVariablesSetRequestedEvent(string RequestId, ImmutableDictionary<string, object> Values)
    : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(RequestId), RequestId),
        new(nameof(Values), Values),
    ];
}
