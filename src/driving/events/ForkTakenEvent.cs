#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Events;

/// <summary>
/// The bike took a fork: <paramref name="Taken"/> at split <paramref name="SplitIndex"/> of the route,
/// <paramref name="DetourDepth"/> detours deep (0 on the main route). A wrong fork (<paramref name="Correct"/> false) led
/// onto a detour that added <paramref name="AddedDistance"/>. <paramref name="Path"/> is how far the bike had ridden,
/// and <paramref name="Remaining"/> how far it still has to go from there, taking every fork the right way.
/// </summary>
public sealed record ForkTakenEvent(
    int SplitIndex,
    int DetourDepth,
    ForkSide Taken,
    bool Correct,
    float AddedDistance,
    float Path,
    float Remaining) : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(SplitIndex), SplitIndex),
        new(nameof(DetourDepth), DetourDepth),
        new(nameof(Taken), Taken.ToString()),
        new(nameof(Correct), Correct),
        new(nameof(AddedDistance), AddedDistance),
        new(nameof(Path), Path),
        new(nameof(Remaining), Remaining),
    ];
}
