#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Story.Events;

/// <summary>The story waits for a <see cref="StoryChoiceSelectedEvent"/> with the same <paramref name="Turn"/>.</summary>
public sealed record StoryChoicesEvent(string StoryId, int Turn, ImmutableList<StoryChoice> Choices)
    : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(StoryId), StoryId),
        new(nameof(Turn), Turn),
        new(nameof(Choices), Choices.Select(choice => choice.ToString()).ToList()),
    ];
}
