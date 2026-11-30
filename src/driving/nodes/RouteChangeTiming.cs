#nullable enable

using System;
using System.Diagnostics;
using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Driving.Events;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>Publishes how long a part of the driving scene took to take in a changed road, as telemetry.</summary>
internal static class RouteChangeTiming
{
    /// <summary>Publishes a <see cref="RouteChangeAppliedEvent"/> for <paramref name="part"/>, timed by <paramref name="watch"/>.</summary>
    public static void Publish(Action<DomainEventDto>? emit, string part, int revision, Stopwatch watch) =>
        Publish(emit, part, revision, watch.Elapsed.TotalMilliseconds);

    /// <summary>Publishes a <see cref="RouteChangeAppliedEvent"/> for <paramref name="part"/>, which took <paramref name="milliseconds"/>.</summary>
    public static void Publish(Action<DomainEventDto>? emit, string part, int revision, double milliseconds) =>
        emit?.Invoke(new DomainEventDto { Value = new RouteChangeAppliedEvent(part, revision, milliseconds) });
}
