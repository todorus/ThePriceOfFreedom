#nullable enable

using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Driving.Events;

/// <summary>The bike reached the target of a drive of <paramref name="Distance"/> metres.</summary>
public sealed record DriveArrivedEvent(float Distance) : IDomainEvent;
