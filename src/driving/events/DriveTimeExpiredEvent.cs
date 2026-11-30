#nullable enable

using System;
using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.Driving.Events;

/// <summary>
/// The drive's time limit of <paramref name="Limit"/> ran out before the bike arrived, with the bike
/// <paramref name="Path"/> metres along the road: the drive has failed. It is published once, by the drive's clock, and
/// the drive does not finish any more: no <see cref="DriveFinishedEvent"/> follows, so a mission's story does not go on.
/// The player restarts the drive or leaves it for the start menu.
/// </summary>
public sealed record DriveTimeExpiredEvent(TimeSpan Limit, float Path) : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(Limit), Limit.TotalSeconds),
        new(nameof(Path), Path),
    ];
}
