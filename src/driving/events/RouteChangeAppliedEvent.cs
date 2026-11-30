#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.Driving.Events;

/// <summary>
/// How long <paramref name="Part"/> of the driving scene took, on the main thread, to take in the road at
/// <paramref name="Revision"/>: building it on past a fork, dropping it far behind the bike, or what a part of the scene
/// does with the changed road (including whatever it hands on synchronously). Measured so that a hitch when the bike
/// takes a fork can be put down to the part that caused it.
/// </summary>
public sealed record RouteChangeAppliedEvent(string Part, int Revision, double Milliseconds) : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(Part), Part),
        new(nameof(Revision), Revision),
        new(nameof(Milliseconds), Milliseconds),
    ];
}
