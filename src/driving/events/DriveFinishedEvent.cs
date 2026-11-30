#nullable enable

using System;
using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.Driving.Events;

/// <summary>
/// The bike arrived after <paramref name="Elapsed"/> on a drive with the time limit <paramref name="Limit"/>, or none,
/// and <paramref name="DeadlineMet"/> says whether it was in time (always, without a limit; see
/// <c>Countdown.DeadlineMet</c>). It is published once, by the drive's clock, as the clock stops, when the drive is
/// completed. A drive whose time ran out has failed (<see cref="DriveTimeExpiredEvent"/>) and never finishes, so
/// <paramref name="DeadlineMet"/> is always true.
/// </summary>
public sealed record DriveFinishedEvent(TimeSpan Elapsed, TimeSpan? Limit, bool DeadlineMet)
    : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(Elapsed), Elapsed.TotalSeconds),
        new(nameof(Limit), Limit?.TotalSeconds),
        new(nameof(DeadlineMet), DeadlineMet),
    ];
}
