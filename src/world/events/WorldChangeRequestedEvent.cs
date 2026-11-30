#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.World.Events;

/// <summary>
/// Asks the world state's owner to merge changed instances into the latest world. It answers with exactly one
/// <see cref="WorldStateChangedEvent"/> carrying the same <paramref name="RequestId"/>, preceded by a
/// <see cref="WorldChangeConflictEvent"/> if someone else changed one of the instances after
/// <paramref name="BasedOnRevision"/>.
/// </summary>
/// <param name="RequestId">A stable id the requester recognises the answer by.</param>
/// <param name="BasedOnRevision">The revision of the world the changes were made from.</param>
/// <param name="Changes">The changed instances, each replacing the instance of its type with its id.</param>
/// <param name="TimeAdvance">How many steps time moved; 0 when the change leaves time alone.</param>
/// <param name="Calls">What made the changes, such as the story functions a read called, for telemetry.</param>
public sealed record WorldChangeRequestedEvent(
    string RequestId,
    long BasedOnRevision,
    ImmutableList<IIdentifiable> Changes,
    int TimeAdvance,
    ImmutableList<string> Calls) : IDomainEvent, ITelemetrySerializable
{
    /// <summary>The changes as type and id, since the instances themselves would only be written as their id.</summary>
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(RequestId), RequestId),
        new(nameof(BasedOnRevision), BasedOnRevision),
        new(nameof(Changes), Changes.Select(change => $"{change.GetType().Name} {change.Id}").ToList()),
        new(nameof(TimeAdvance), TimeAdvance),
        new(nameof(Calls), Calls),
    ];
}
