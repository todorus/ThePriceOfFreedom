#nullable enable

using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Events;

/// <summary>
/// A drive of <paramref name="Distance"/> metres with <paramref name="Forks"/> forks started, laid out from
/// <paramref name="Seed"/>. Asking for a drive of that distance and forks with that seed
/// (<see cref="DriveRequestedEvent.Seed"/>) plays the same drive again. <paramref name="Forks"/> is what the drive has:
/// none on a highway that cannot split, whatever was asked for. <paramref name="Generation"/> tells it
/// apart from the other drives played in the same scene. <paramref name="Direction"/> is which way it runs across the
/// screen; a drive plays again only in the same direction.
/// </summary>
public sealed record DriveStartedEvent(int Seed, float Distance, int Forks, int Generation, TravelDirection Direction)
    : IDomainEvent;
