#nullable enable

using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Driving.Events;

/// <summary>
/// A tester pressed the debug skip in a drive (debug builds only): the bike is taken to be at the target, and the drive
/// ends as an arrival does. Published so telemetry shows that the drive was skipped, not ridden. Nothing needs to
/// answer it.
/// </summary>
/// <param name="Path">How far the bike had ridden along the road, in metres.</param>
/// <param name="Target">Where the target was, as a path distance, including every detour taken.</param>
public sealed record DriveSkippedEvent(float Path, float Target) : IDomainEvent;
