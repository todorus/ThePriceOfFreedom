#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace InteractiveFiction.Driving.Events;

/// <summary>
/// A frame of the drive that took long enough to show: <paramref name="FrameMs"/> of wall time since the frame before,
/// in which the engine ran <paramref name="PhysicsSteps"/> physics steps. The bike, the camera and the traffic move once
/// per physics step, so more than one step in a frame shows on screen as everything jumping forward at once.
/// <paramref name="ProcessMs"/> and <paramref name="PhysicsMs"/> are the engine's own measure of the frame before
/// (<c>Performance</c>'s process and physics times). <paramref name="Revision"/> is the road's revision at the time, and
/// <paramref name="Path"/> how far the bike had ridden, so a hitch can be laid next to the <see cref="ForkTakenEvent"/>
/// that preceded it. <paramref name="GcPauseMs"/> is how long the .NET garbage collector paused the game in that time,
/// and <paramref name="GcGen2"/> how many full collections it ran, so a hitch the collector caused can be told apart.
/// </summary>
public sealed record FrameHitchEvent(
    double FrameMs,
    int PhysicsSteps,
    double ProcessMs,
    double PhysicsMs,
    int Revision,
    float Path,
    double GcPauseMs,
    int GcGen2) : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(FrameMs), FrameMs),
        new(nameof(PhysicsSteps), PhysicsSteps),
        new(nameof(ProcessMs), ProcessMs),
        new(nameof(PhysicsMs), PhysicsMs),
        new(nameof(Revision), Revision),
        new(nameof(Path), Path),
        new(nameof(GcPauseMs), GcPauseMs),
        new(nameof(GcGen2), GcGen2),
    ];
}
