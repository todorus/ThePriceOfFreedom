#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story gave these directions, in order, since it last showed something. Published just before the
/// <see cref="StoryLineEvent"/>, <see cref="StoryChoicesEvent"/> or <see cref="StoryEndedEvent"/> of the same
/// <paramref name="Turn"/>, which they come with. Nothing answers it.
/// </summary>
public sealed record StoryDirectionsEvent(string StoryId, int Turn, ImmutableList<IStoryDirection> Directions)
    : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(StoryId), StoryId),
        new(nameof(Turn), Turn),
        new(nameof(Directions), Directions.Select(direction => direction.ToString()).ToList()),
    ];
}
