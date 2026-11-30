#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Locations.Events;

/// <summary>
/// The story's choices of <paramref name="Turn"/> are these conversations and missions, and the map is the view in
/// use: the player picks one at its location, answered with a <see cref="MapOptionChosenEvent"/> with the same turn.
/// </summary>
public sealed record MapOptionsOfferedEvent(string StoryId, int Turn, ImmutableList<MapOption> Options)
    : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(StoryId), StoryId),
        new(nameof(Turn), Turn),
        new(nameof(Options), Options.Select(Describe).ToList()),
    ];

    private static string Describe(MapOption option) => option.Destination is { } destination
        ? $"{option.Index} {option.Kind} {option.Location}>{destination}"
        : $"{option.Index} {option.Kind} {option.Location}";
}
