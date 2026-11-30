#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.World.Events;

/// <summary>
/// The latest world. Published by the world state's owner when the world is first built, after every applied
/// change, and in answer to a <see cref="WorldStateRequestedEvent"/>. Every consumer that reads the world keeps the
/// one with the highest <paramref name="Revision"/>.
/// </summary>
/// <param name="World">The world as it is now.</param>
/// <param name="Revision">How many changes have been applied to it; 0 for the world as it starts.</param>
/// <param name="RequestId">
/// The <see cref="WorldChangeRequestedEvent.RequestId"/> this state answers, or <c>null</c> when it answers no change.
/// </param>
public sealed record WorldStateChangedEvent(GameWorld World, long Revision, string? RequestId)
    : IDomainEvent, ITelemetrySerializable
{
    /// <summary>The revision, the time and the request, not the whole world: the changes are recorded by the request.</summary>
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(Revision), Revision),
        new("Now", World.Now),
        new(nameof(RequestId), RequestId),
    ];
}
