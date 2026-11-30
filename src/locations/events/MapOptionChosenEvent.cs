#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.Locations.Events;

/// <summary>
/// The player picked the map option that is the story's choice <paramref name="Index"/>, answering the
/// <see cref="MapOptionsOfferedEvent"/> of <paramref name="Turn"/>. A pick for any other turn, or of an option not
/// offered, is ignored.
/// </summary>
public sealed record MapOptionChosenEvent(string StoryId, int Turn, int Index) : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(StoryId), StoryId),
        new(nameof(Turn), Turn),
        new(nameof(Index), Index),
    ];
}
